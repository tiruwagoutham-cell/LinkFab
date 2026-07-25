import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import { fileURLToPath } from "node:url";

import Ajv2020 from "ajv/dist/2020.js";
import addFormats from "ajv-formats";

const moduleDirectory = dirname(fileURLToPath(import.meta.url));
const schemaPath = resolve(
  moduleDirectory,
  "../samples/part-washer/acceptance-package.schema.json",
);
const schema = JSON.parse(readFileSync(schemaPath, "utf8"));
const ajv = new Ajv2020({
  allErrors: true,
  strict: true,
});
addFormats(ajv);
const validateSchema = ajv.compile(schema);

const requiredParameterCodes = new Set([
  "INNER_DIAMETER",
  "OUTER_DIAMETER",
  "THICKNESS",
]);
const requiredArtifactTypes = new Set(["STEP", "GLB"]);

export function validateWasherAcceptancePackage(
  acceptancePackage,
  options = {},
) {
  const schemaValid = validateSchema(acceptancePackage);
  const errors = schemaValid
    ? []
    : validateSchema.errors.map(
        (error) =>
          `SCHEMA_VALIDATION:${error.instancePath || "/"}:${error.message}`,
      );

  const blockers = [];
  const discoveryRequired = new Set();
  if (!acceptancePackage || typeof acceptancePackage !== "object") {
    return createValidationResult(errors, blockers, 0, []);
  }

  const parameters = Array.isArray(acceptancePackage.parameters)
    ? acceptancePackage.parameters
    : [];
  const standardModels = Array.isArray(acceptancePackage.standardModels)
    ? acceptancePackage.standardModels
    : [];
  const invalidCases = Array.isArray(acceptancePackage.invalidCases)
    ? acceptancePackage.invalidCases
    : [];
  const parameterByCode = new Map();
  const parameterIds = new Set();
  const equationNames = new Set();

  if (acceptancePackage.source?.configurationStatus === "PENDING_DISCOVERY") {
    discoveryRequired.add("CONFIGURATION");
  }

  for (const parameter of parameters) {
    if (!parameter || typeof parameter !== "object") {
      continue;
    }

    addUnique(
      parameterByCode,
      parameter.parameterCode,
      parameter,
      "DUPLICATE_PARAMETER_CODE",
      errors,
    );
    addToUniqueSet(
      parameterIds,
      parameter.parameterId,
      "DUPLICATE_PARAMETER_ID",
      errors,
    );
    if (parameter.binding?.status === "PENDING_DISCOVERY") {
      discoveryRequired.add("EQUATION_BINDINGS");
    } else {
      addToUniqueSet(
        equationNames,
        parameter.binding?.equationName,
        "DUPLICATE_EQUATION_BINDING",
        errors,
      );
      if (acceptancePackage.source?.configurationStatus !== "CONFIRMED") {
        errors.push(
          `CONFIRMED_BINDING_REQUIRES_CONFIGURATION:${parameter.parameterCode ?? "UNKNOWN"}`,
        );
      } else if (
        parameter.binding?.configuration !==
        acceptancePackage.source?.configuration
      ) {
        errors.push(
          `BINDING_CONFIGURATION_MISMATCH:${parameter.parameterCode ?? "UNKNOWN"}`,
        );
      }
    }
  }

  for (const parameterCode of requiredParameterCodes) {
    if (!parameterByCode.has(parameterCode)) {
      errors.push(`REQUIRED_PARAMETER_MISSING:${parameterCode}`);
    }
  }

  validateNamingRule(
    acceptancePackage.namingRule,
    parameterByCode,
    errors,
  );
  validateRequiredArtifacts(acceptancePackage.requiredArtifacts, errors);
  validateStandardModels(
    standardModels,
    parameterByCode,
    acceptancePackage.namingRule,
    errors,
  );
  validateInvalidCases(invalidCases, parameterByCode, standardModels, errors);

  if (acceptancePackage.provenance !== "USER_PROVIDED") {
    blockers.push("USER_PROVIDED_DATA_REQUIRED");
  }

  if (options.actualSourceChecksum === undefined) {
    blockers.push("SOURCE_FILE_NOT_VERIFIED");
  } else if (
    options.actualSourceChecksum !== acceptancePackage.source?.checksum
  ) {
    errors.push("SOURCE_CHECKSUM_MISMATCH");
  }

  if (acceptancePackage.businessApproval?.status !== "APPROVED") {
    blockers.push("BUSINESS_APPROVAL_REQUIRED");
  }

  return createValidationResult(
    errors,
    blockers,
    standardModels.length,
    [...discoveryRequired],
  );
}

export function compareWasherReceipt(
  acceptancePackage,
  caseId,
  receipt,
  options = {},
) {
  const mismatches = [];
  const acceptanceCase = acceptancePackage.standardModels?.find(
    (candidate) => candidate.caseId === caseId,
  );

  if (!acceptanceCase) {
    return {
      passed: false,
      mismatches: [`UNKNOWN_CASE_ID:${caseId}`],
    };
  }

  if (
    acceptancePackage.source.configurationStatus === "PENDING_DISCOVERY" ||
    acceptancePackage.parameters.some(
      (parameter) => parameter.binding?.status === "PENDING_DISCOVERY",
    )
  ) {
    return {
      passed: false,
      mismatches: ["BINDING_PENDING_DISCOVERY"],
    };
  }

  if (receipt.status !== "SUCCEEDED" || receipt.finalStage !== "COMPLETE") {
    mismatches.push(
      `RECEIPT_NOT_SUCCEEDED:${receipt.status ?? "UNKNOWN"}:${receipt.finalStage ?? "UNKNOWN"}`,
    );
  }
  if (receipt.resolvedModelName !== acceptanceCase.expectedModelName) {
    mismatches.push(
      `MODEL_NAME_MISMATCH:expected=${acceptanceCase.expectedModelName}:actual=${receipt.resolvedModelName ?? "MISSING"}`,
    );
  }
  if (receipt.source?.sourceChecksum !== acceptancePackage.source.checksum) {
    mismatches.push("SOURCE_CHECKSUM_MISMATCH");
  }
  if (receipt.resolvedDocument?.documentType !== "PART") {
    mismatches.push("DOCUMENT_TYPE_MISMATCH");
  }
  if (
    receipt.resolvedDocument?.configuration !==
    acceptancePackage.source.configuration
  ) {
    mismatches.push("CONFIGURATION_MISMATCH");
  }
  if (receipt.rebuild?.status !== "PASSED") {
    mismatches.push(
      `REBUILD_NOT_PASSED:${receipt.rebuild?.status ?? "MISSING"}`,
    );
  }
  if (Array.isArray(receipt.errors) && receipt.errors.length > 0) {
    mismatches.push(`RECEIPT_ERRORS_PRESENT:${receipt.errors.length}`);
  }

  const expectedReadback = valuesByCode(acceptanceCase.expectedReadback);
  for (const parameter of acceptancePackage.parameters) {
    const expected = expectedReadback.get(parameter.parameterCode);
    const write = receipt.writes?.find(
      (candidate) =>
        candidate.target?.targetKind === "ROOT_DOCUMENT" &&
        candidate.target?.fieldKind === "EQUATION" &&
        candidate.target?.configuration ===
          parameter.binding.configuration &&
        candidate.target?.equationName === parameter.binding.equationName,
    );

    if (!write) {
      mismatches.push(`MISSING_WRITE:${parameter.parameterCode}`);
      continue;
    }
    if (write.status !== "APPLIED") {
      mismatches.push(
        `WRITE_NOT_APPLIED:${parameter.parameterCode}:${write.status ?? "MISSING"}`,
      );
    }
    if (
      !expected ||
      write.unit !== expected.unit ||
      !numbersEqual(
        write.readbackValue,
        expected.value,
        parameter.readbackTolerance,
      )
    ) {
      mismatches.push(
        `READBACK_MISMATCH:${parameter.parameterCode}:expected=${expected?.value ?? "MISSING"}:actual=${write.readbackValue ?? "MISSING"}`,
      );
    }
  }

  const requiredArtifacts =
    options.requiredArtifacts ?? acceptancePackage.requiredArtifacts;
  if (!Array.isArray(requiredArtifacts) || requiredArtifacts.length === 0) {
    mismatches.push("REQUIRED_ARTIFACT_OVERRIDE_EMPTY");
  }
  for (const artifactType of requiredArtifacts ?? []) {
    if (!acceptancePackage.requiredArtifacts.includes(artifactType)) {
      mismatches.push(`UNKNOWN_REQUIRED_ARTIFACT_OVERRIDE:${artifactType}`);
      continue;
    }

    const artifact = receipt.artifacts?.find(
      (candidate) =>
        candidate.type === artifactType &&
        candidate.validation?.status === "VALID",
    );
    if (!artifact) {
      mismatches.push(`MISSING_VALID_ARTIFACT:${artifactType}`);
    }
  }

  return {
    passed: mismatches.length === 0,
    mismatches,
  };
}

function validateNamingRule(namingRule, parameterByCode, errors) {
  if (!namingRule || typeof namingRule.pattern !== "string") {
    return;
  }

  const placeholders = [
    ...namingRule.pattern.matchAll(/\{([A-Z][A-Z0-9_]*)\}/g),
  ].map((match) => match[1]);
  const placeholderSet = new Set(placeholders);

  for (const parameterCode of parameterByCode.keys()) {
    if (!placeholderSet.has(parameterCode)) {
      errors.push(`NAMING_PLACEHOLDER_MISSING:${parameterCode}`);
    }
  }
  for (const placeholder of placeholderSet) {
    if (!parameterByCode.has(placeholder)) {
      errors.push(`UNKNOWN_NAMING_PLACEHOLDER:${placeholder}`);
    }
  }
}

function validateRequiredArtifacts(artifacts, errors) {
  const artifactSet = new Set(Array.isArray(artifacts) ? artifacts : []);
  for (const artifactType of requiredArtifactTypes) {
    if (!artifactSet.has(artifactType)) {
      errors.push(`REQUIRED_ARTIFACT_MISSING:${artifactType}`);
    }
  }
}

function validateStandardModels(
  standardModels,
  parameterByCode,
  namingRule,
  errors,
) {
  if (standardModels.length < 20 || standardModels.length > 50) {
    errors.push(`STANDARD_MODEL_COUNT:${standardModels.length}`);
  }

  const caseIds = new Set();
  const modelNames = new Set();
  const inputFingerprints = new Set();
  const caseKinds = new Set();

  for (const model of standardModels) {
    if (!model || typeof model !== "object") {
      continue;
    }

    addToUniqueSet(caseIds, model.caseId, "DUPLICATE_CASE_ID", errors);
    addToUniqueSet(
      modelNames,
      model.expectedModelName,
      "DUPLICATE_MODEL_NAME",
      errors,
    );
    caseKinds.add(model.caseKind);

    const input = validateValueSet(
      model.input,
      parameterByCode,
      model.caseId,
      "INPUT",
      errors,
    );
    const readback = validateValueSet(
      model.expectedReadback,
      parameterByCode,
      model.caseId,
      "EXPECTED_READBACK",
      errors,
    );
    validateDimensions(
      model.expectedKeyDimensions,
      parameterByCode,
      readback,
      model.caseId,
      errors,
    );

    const geometryErrors = validateWasherGeometry(input);
    if (geometryErrors.length > 0) {
      errors.push(
        `STANDARD_GEOMETRY_INVALID:${model.caseId}:${geometryErrors.join(",")}`,
      );
    }

    const inputFingerprint = canonicalValues(input);
    if (inputFingerprints.has(inputFingerprint)) {
      errors.push(`DUPLICATE_STANDARD_INPUT:${model.caseId}`);
    } else {
      inputFingerprints.add(inputFingerprint);
    }

    for (const [parameterCode, inputValue] of input) {
      const readbackValue = readback.get(parameterCode);
      if (
        !readbackValue ||
        inputValue.unit !== readbackValue.unit ||
        inputValue.value !== readbackValue.value
      ) {
        errors.push(
          `EXPECTED_READBACK_MISMATCH:${model.caseId}:${parameterCode}`,
        );
      }
    }

    const expectedName = renderModelName(namingRule, input);
    if (
      expectedName !== undefined &&
      expectedName !== model.expectedModelName
    ) {
      errors.push(
        `EXPECTED_MODEL_NAME_MISMATCH:${model.caseId}:expected=${expectedName}:actual=${model.expectedModelName}`,
      );
    }
  }

  if (!caseKinds.has("NORMAL")) {
    errors.push("NORMAL_CASE_REQUIRED");
  }
  if (!caseKinds.has("BOUNDARY")) {
    errors.push("BOUNDARY_CASE_REQUIRED");
  }
}

function validateInvalidCases(
  invalidCases,
  parameterByCode,
  standardModels,
  errors,
) {
  if (invalidCases.length < 3) {
    errors.push(`INVALID_CASE_COUNT:${invalidCases.length}`);
  }

  const caseIds = new Set(
    standardModels
      .filter((model) => model && typeof model === "object")
      .map((model) => model.caseId),
  );
  const errorCodes = new Set();

  for (const invalidCase of invalidCases) {
    if (!invalidCase || typeof invalidCase !== "object") {
      continue;
    }
    addToUniqueSet(
      caseIds,
      invalidCase.caseId,
      "DUPLICATE_CASE_ID",
      errors,
    );
    addToUniqueSet(
      errorCodes,
      invalidCase.expectedErrorCode,
      "DUPLICATE_EXPECTED_ERROR_CODE",
      errors,
    );
    const invalidInput = validateValueSet(
      invalidCase.input,
      parameterByCode,
      invalidCase.caseId,
      "INVALID_INPUT",
      errors,
    );
    const actualErrorCodes = validateWasherGeometry(invalidInput);
    if (!actualErrorCodes.includes(invalidCase.expectedErrorCode)) {
      errors.push(
        `INVALID_CASE_EXPECTATION_MISMATCH:${invalidCase.caseId}:expected=${invalidCase.expectedErrorCode}:actual=${actualErrorCodes.join(",") || "NONE"}`,
      );
    }
  }
}

function validateValueSet(values, parameterByCode, caseId, label, errors) {
  const result = new Map();
  if (!Array.isArray(values)) {
    return result;
  }

  for (const value of values) {
    if (!value || typeof value !== "object") {
      continue;
    }
    if (result.has(value.parameterCode)) {
      errors.push(`${label}_DUPLICATE_PARAMETER:${caseId}:${value.parameterCode}`);
      continue;
    }
    result.set(value.parameterCode, value);

    const parameter = parameterByCode.get(value.parameterCode);
    if (!parameter) {
      errors.push(`${label}_UNKNOWN_PARAMETER:${caseId}:${value.parameterCode}`);
    } else if (parameter.unit !== value.unit) {
      errors.push(`${label}_UNIT_MISMATCH:${caseId}:${value.parameterCode}`);
    }
  }

  for (const parameterCode of parameterByCode.keys()) {
    if (!result.has(parameterCode)) {
      errors.push(`${label}_PARAMETER_MISSING:${caseId}:${parameterCode}`);
    }
  }

  return result;
}

function validateDimensions(
  dimensions,
  parameterByCode,
  expectedReadback,
  caseId,
  errors,
) {
  const dimensionCodes = new Set();
  if (!Array.isArray(dimensions)) {
    return;
  }

  for (const dimension of dimensions) {
    if (!dimension || typeof dimension !== "object") {
      continue;
    }
    addToUniqueSet(
      dimensionCodes,
      dimension.dimensionCode,
      `DUPLICATE_KEY_DIMENSION:${caseId}`,
      errors,
    );
    const parameter = parameterByCode.get(dimension.dimensionCode);
    if (!parameter) {
      errors.push(
        `UNKNOWN_KEY_DIMENSION:${caseId}:${dimension.dimensionCode}`,
      );
    } else if (parameter.unit !== dimension.unit) {
      errors.push(
        `KEY_DIMENSION_UNIT_MISMATCH:${caseId}:${dimension.dimensionCode}`,
      );
    }

    const expectedValue = expectedReadback.get(dimension.dimensionCode);
    if (
      expectedValue &&
      !numbersEqual(
        dimension.value,
        expectedValue.value,
        dimension.tolerance,
      )
    ) {
      errors.push(
        `KEY_DIMENSION_VALUE_MISMATCH:${caseId}:${dimension.dimensionCode}`,
      );
    }
  }

  for (const parameterCode of requiredParameterCodes) {
    if (!dimensionCodes.has(parameterCode)) {
      errors.push(`KEY_DIMENSION_MISSING:${caseId}:${parameterCode}`);
    }
  }
}

function validateWasherGeometry(values) {
  const errors = [];
  const innerDiameter = values.get("INNER_DIAMETER")?.value;
  const outerDiameter = values.get("OUTER_DIAMETER")?.value;
  const thickness = values.get("THICKNESS")?.value;

  if (typeof innerDiameter === "number" && innerDiameter <= 0) {
    errors.push("WASHER_INNER_NOT_POSITIVE");
  }
  if (
    typeof innerDiameter === "number" &&
    typeof outerDiameter === "number" &&
    outerDiameter <= innerDiameter
  ) {
    errors.push("WASHER_INNER_NOT_LESS_THAN_OUTER");
  }
  if (typeof thickness === "number" && thickness <= 0) {
    errors.push("WASHER_THICKNESS_NOT_POSITIVE");
  }

  return errors;
}

function renderModelName(namingRule, values) {
  if (!namingRule || typeof namingRule.pattern !== "string") {
    return undefined;
  }

  return namingRule.pattern.replace(
    /\{([A-Z][A-Z0-9_]*)\}/g,
    (_, parameterCode) => {
      const parameterValue = values.get(parameterCode);
      if (!parameterValue) {
        return `{${parameterCode}}`;
      }
      return formatNumber(
        parameterValue.value,
        namingRule.trimTrailingZeros,
      );
    },
  );
}

function formatNumber(value, trimTrailingZeros) {
  if (!Number.isFinite(value)) {
    return String(value);
  }
  if (trimTrailingZeros) {
    return String(value);
  }
  return value.toFixed(3);
}

function canonicalValues(values) {
  return JSON.stringify(
    [...values.entries()]
      .sort(([left], [right]) => left.localeCompare(right))
      .map(([parameterCode, parameterValue]) => [
        parameterCode,
        parameterValue.value,
        parameterValue.unit,
      ]),
  );
}

function valuesByCode(values) {
  return new Map(
    Array.isArray(values)
      ? values.map((value) => [value.parameterCode, value])
      : [],
  );
}

function numbersEqual(actual, expected, tolerance) {
  return (
    typeof actual === "number" &&
    typeof expected === "number" &&
    Number.isFinite(actual) &&
    Number.isFinite(expected) &&
    Math.abs(actual - expected) <= tolerance
  );
}

function addUnique(map, key, value, errorCode, errors) {
  if (map.has(key)) {
    errors.push(`${errorCode}:${key ?? "MISSING"}`);
  } else {
    map.set(key, value);
  }
}

function addToUniqueSet(set, value, errorCode, errors) {
  if (set.has(value)) {
    errors.push(`${errorCode}:${value ?? "MISSING"}`);
  } else {
    set.add(value);
  }
}

function createValidationResult(
  errors,
  blockers,
  standardModelCount,
  discoveryRequired,
) {
  const valid = errors.length === 0;
  return {
    valid,
    readyForComSpike: valid && blockers.length === 0,
    standardModelCount,
    errors,
    blockers,
    discoveryRequired,
  };
}
