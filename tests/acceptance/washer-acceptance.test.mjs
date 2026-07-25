import assert from "node:assert/strict";
import test from "node:test";

import {
  compareWasherReceipt,
  validateWasherAcceptancePackage,
} from "../../scripts/washer-acceptance-core.mjs";

const sourceChecksum =
  "sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

test("a user-provided package is ready only with 20-50 unique complete models", () => {
  const acceptancePackage = createAcceptancePackage();
  const result = validateWasherAcceptancePackage(acceptancePackage, {
    actualSourceChecksum: sourceChecksum,
  });

  assert.deepEqual(result.errors, []);
  assert.deepEqual(result.blockers, []);
  assert.equal(result.valid, true);
  assert.equal(result.readyForComSpike, true);
  assert.equal(result.standardModelCount, 20);
});

test("a synthetic package can document the format without claiming real readiness", () => {
  const acceptancePackage = createAcceptancePackage({
    provenance: "SYNTHETIC_TEST",
    approvalStatus: "NOT_REVIEWED",
  });
  const result = validateWasherAcceptancePackage(acceptancePackage);

  assert.equal(result.valid, true);
  assert.equal(result.readyForComSpike, false);
  assert.deepEqual(result.errors, []);
  assert.deepEqual(result.blockers, [
    "USER_PROVIDED_DATA_REQUIRED",
    "SOURCE_FILE_NOT_VERIFIED",
    "BUSINESS_APPROVAL_REQUIRED",
  ]);
});

test("unknown configuration and equations are explicit discovery work, not guessed blockers", () => {
  const acceptancePackage = createAcceptancePackage();
  acceptancePackage.source.configurationStatus = "PENDING_DISCOVERY";
  acceptancePackage.source.configuration = null;
  acceptancePackage.parameters = acceptancePackage.parameters.map(
    (parameter) => ({
      ...parameter,
      binding: {
        status: "PENDING_DISCOVERY",
      },
    }),
  );

  const result = validateWasherAcceptancePackage(acceptancePackage, {
    actualSourceChecksum: sourceChecksum,
  });

  assert.equal(result.valid, true);
  assert.equal(result.readyForComSpike, true);
  assert.deepEqual(result.errors, []);
  assert.deepEqual(result.blockers, []);
  assert.deepEqual(result.discoveryRequired, [
    "CONFIGURATION",
    "EQUATION_BINDINGS",
  ]);

  assert.deepEqual(
    compareWasherReceipt(
      acceptancePackage,
      acceptancePackage.standardModels[0].caseId,
      createReceipt(
        createAcceptancePackage(),
        acceptancePackage.standardModels[0],
      ),
    ),
    {
      passed: false,
      mismatches: ["BINDING_PENDING_DISCOVERY"],
    },
  );
});

test("duplicate inputs, duplicate names and mismatched readbacks are rejected", () => {
  const acceptancePackage = createAcceptancePackage();
  acceptancePackage.standardModels[1].input =
    acceptancePackage.standardModels[0].input;
  acceptancePackage.standardModels[2].expectedModelName =
    acceptancePackage.standardModels[0].expectedModelName;
  acceptancePackage.standardModels[3].expectedReadback[0].value = 999;
  acceptancePackage.standardModels[4].expectedKeyDimensions[1].value = 999;
  acceptancePackage.standardModels[5].input[1].value =
    acceptancePackage.standardModels[5].input[0].value;

  const result = validateWasherAcceptancePackage(acceptancePackage, {
    actualSourceChecksum: sourceChecksum,
  });

  assert.equal(result.valid, false);
  assert.match(result.errors.join("\n"), /DUPLICATE_STANDARD_INPUT/);
  assert.match(result.errors.join("\n"), /DUPLICATE_MODEL_NAME/);
  assert.match(result.errors.join("\n"), /EXPECTED_READBACK_MISMATCH/);
  assert.match(result.errors.join("\n"), /KEY_DIMENSION_VALUE_MISMATCH/);
  assert.match(result.errors.join("\n"), /STANDARD_GEOMETRY_INVALID/);
});

test("normal, boundary and invalid cases are mandatory and independently named", () => {
  const acceptancePackage = createAcceptancePackage();
  acceptancePackage.standardModels = acceptancePackage.standardModels.filter(
    (model) => model.caseKind !== "BOUNDARY",
  );
  acceptancePackage.invalidCases = acceptancePackage.invalidCases.slice(0, 2);
  acceptancePackage.invalidCases[0].expectedErrorCode =
    "WASHER_THICKNESS_NOT_POSITIVE";

  const result = validateWasherAcceptancePackage(acceptancePackage, {
    actualSourceChecksum: sourceChecksum,
  });

  assert.equal(result.valid, false);
  assert.match(result.errors.join("\n"), /BOUNDARY_CASE_REQUIRED/);
  assert.match(result.errors.join("\n"), /INVALID_CASE_COUNT/);
  assert.match(result.errors.join("\n"), /INVALID_CASE_EXPECTATION_MISMATCH/);
});

test("receipt comparison checks model name, readbacks, rebuild and artifacts", () => {
  const acceptancePackage = createAcceptancePackage();
  const acceptanceCase = acceptancePackage.standardModels[0];
  const receipt = createReceipt(acceptancePackage, acceptanceCase);

  assert.deepEqual(
    compareWasherReceipt(acceptancePackage, acceptanceCase.caseId, receipt),
    {
      passed: true,
      mismatches: [],
    },
  );

  receipt.resolvedModelName = "WRONG-NAME";
  receipt.writes[0].readbackValue = 999;
  receipt.rebuild.status = "FAILED";
  receipt.artifacts = receipt.artifacts.filter(
    (artifact) => artifact.type !== "GLB",
  );

  const comparison = compareWasherReceipt(
    acceptancePackage,
    acceptanceCase.caseId,
    receipt,
  );

  assert.equal(comparison.passed, false);
  assert.match(comparison.mismatches.join("\n"), /MODEL_NAME_MISMATCH/);
  assert.match(comparison.mismatches.join("\n"), /READBACK_MISMATCH/);
  assert.match(comparison.mismatches.join("\n"), /REBUILD_NOT_PASSED/);
  assert.match(comparison.mismatches.join("\n"), /MISSING_VALID_ARTIFACT:GLB/);
});

test("the COM spike can require STEP without weakening full acceptance", () => {
  const acceptancePackage = createAcceptancePackage();
  const acceptanceCase = acceptancePackage.standardModels[0];
  const receipt = createReceipt(acceptancePackage, acceptanceCase);
  receipt.artifacts = receipt.artifacts.filter(
    (artifact) => artifact.type === "STEP",
  );

  assert.equal(
    compareWasherReceipt(acceptancePackage, acceptanceCase.caseId, receipt)
      .passed,
    false,
  );
  assert.deepEqual(
    compareWasherReceipt(
      acceptancePackage,
      acceptanceCase.caseId,
      receipt,
      {
        requiredArtifacts: ["STEP"],
      },
    ),
    {
      passed: true,
      mismatches: [],
    },
  );
});

function createAcceptancePackage(options = {}) {
  const provenance = options.provenance ?? "USER_PROVIDED";
  const approvalStatus = options.approvalStatus ?? "APPROVED";
  const standardModels = Array.from({ length: 20 }, (_, index) => {
    const innerDiameter = 5 + index;
    const outerDiameter = 12 + index * 2;
    const thickness = 1 + (index % 4) * 0.5;
    const values = {
      INNER_DIAMETER: innerDiameter,
      OUTER_DIAMETER: outerDiameter,
      THICKNESS: thickness,
    };

    return {
      caseId: `washer-standard-${String(index + 1).padStart(3, "0")}`,
      caseKind: index === 0 || index === 19 ? "BOUNDARY" : "NORMAL",
      expectedModelName: `W-${innerDiameter}-${outerDiameter}-${thickness}`,
      input: toValues(values),
      expectedReadback: toValues(values),
      expectedKeyDimensions: toValues(values).map((value) => ({
        dimensionCode: value.parameterCode,
        value: value.value,
        unit: value.unit,
        tolerance: 0.001,
      })),
    };
  });

  return {
    schema: "linkfab-washer-acceptance.v1",
    packageId: "washer-acceptance-001",
    provenance,
    source: {
      fileName: "washer.SLDPRT",
      privateRelativePath: "private/washer.SLDPRT",
      checksum: sourceChecksum,
      documentType: "PART",
      configurationStatus: "CONFIRMED",
      configuration: "Default",
      solidWorksVersion: "33.5.0.0053",
    },
    parameters: [
      createParameter("INNER_DIAMETER", "washer-inner-diameter", "D_INNER"),
      createParameter("OUTER_DIAMETER", "washer-outer-diameter", "D_OUTER"),
      createParameter("THICKNESS", "washer-thickness", "THICKNESS"),
    ],
    namingRule: {
      pattern: "W-{INNER_DIAMETER}-{OUTER_DIAMETER}-{THICKNESS}",
      trimTrailingZeros: true,
    },
    requiredArtifacts: ["STEP", "GLB"],
    standardModels,
    invalidCases: [
      {
        caseId: "washer-invalid-inner-equals-outer",
        input: toValues({
          INNER_DIAMETER: 20,
          OUTER_DIAMETER: 20,
          THICKNESS: 1,
        }),
        expectedErrorCode: "WASHER_INNER_NOT_LESS_THAN_OUTER",
      },
      {
        caseId: "washer-invalid-zero-thickness",
        input: toValues({
          INNER_DIAMETER: 10,
          OUTER_DIAMETER: 20,
          THICKNESS: 0,
        }),
        expectedErrorCode: "WASHER_THICKNESS_NOT_POSITIVE",
      },
      {
        caseId: "washer-invalid-negative-inner",
        input: toValues({
          INNER_DIAMETER: -1,
          OUTER_DIAMETER: 20,
          THICKNESS: 1,
        }),
        expectedErrorCode: "WASHER_INNER_NOT_POSITIVE",
      },
    ],
    businessApproval: {
      status: approvalStatus,
      approvedBy: approvalStatus === "APPROVED" ? "business-owner" : null,
      approvedAt:
        approvalStatus === "APPROVED" ? "2026-07-25T03:30:00Z" : null,
    },
  };
}

function createParameter(parameterCode, parameterId, equationName) {
  return {
    parameterCode,
    parameterId,
    unit: "mm",
    readbackTolerance: 0.001,
    binding: {
      targetKind: "ROOT_DOCUMENT",
      fieldKind: "EQUATION",
      configuration: "Default",
      equationName,
    },
  };
}

function toValues(values) {
  return Object.entries(values).map(([parameterCode, value]) => ({
    parameterCode,
    value,
    unit: "mm",
  }));
}

function createReceipt(acceptancePackage, acceptanceCase) {
  return {
    status: "SUCCEEDED",
    finalStage: "COMPLETE",
    resolvedModelName: acceptanceCase.expectedModelName,
    source: {
      sourceChecksum: acceptancePackage.source.checksum,
    },
    resolvedDocument: {
      documentType: "PART",
      configuration: "Default",
      components: [],
    },
    writes: acceptancePackage.parameters.map((parameter) => {
      const expected = acceptanceCase.expectedReadback.find(
        (value) => value.parameterCode === parameter.parameterCode,
      );

      return {
        commandId: `write-${parameter.parameterCode.toLowerCase()}`,
        target: parameter.binding,
        requestedValue: expected.value,
        readbackValue: expected.value,
        unit: expected.unit,
        status: "APPLIED",
      };
    }),
    rebuild: {
      status: "PASSED",
      warnings: [],
      errors: [],
    },
    artifacts: acceptancePackage.requiredArtifacts.map((type) => ({
      type,
      validation: {
        status: "VALID",
      },
    })),
    errors: [],
  };
}
