import { createHash } from "node:crypto";
import { readFile, writeFile } from "node:fs/promises";
import { dirname, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const repositoryRoot = resolve(
  dirname(fileURLToPath(import.meta.url)),
  "..",
);
const sampleDirectory = resolve(repositoryRoot, "samples/part-washer");
const matrixPath = resolve(sampleDirectory, "model-matrix.json");
const discoveryPath = resolve(sampleDirectory, "binding-discovery.json");
const sourcePath = resolve(sampleDirectory, "private/washer.SLDPRT");
const outputPath = resolve(sampleDirectory, "acceptance-package.json");

const matrix = JSON.parse(await readFile(matrixPath, "utf8"));
const discovery = JSON.parse(await readFile(discoveryPath, "utf8"));
const sourceBytes = await readFile(sourcePath);
const sourceChecksum = `sha256:${createHash("sha256")
  .update(sourceBytes)
  .digest("hex")}`;

assertConfirmedMatrix(matrix);

const parameterDefinitions = [
  {
    parameterCode: "INNER_DIAMETER",
    parameterId: "washer-inner-diameter",
  },
  {
    parameterCode: "OUTER_DIAMETER",
    parameterId: "washer-outer-diameter",
  },
  {
    parameterCode: "THICKNESS",
    parameterId: "washer-thickness",
  },
];
const bindingByParameterCode = assertBindingDiscovery(
  discovery,
  sourceChecksum,
  parameterDefinitions,
);

const acceptancePackage = {
  schema: "linkfab-washer-acceptance.v1",
  packageId: "washer-acceptance-001",
  provenance: "USER_PROVIDED",
  source: {
    fileName: "washer.SLDPRT",
    privateRelativePath: "private/washer.SLDPRT",
    checksum: sourceChecksum,
    documentType: "PART",
    configurationStatus: "CONFIRMED",
    configuration: discovery.activeConfiguration,
    solidWorksVersion: "33.5.0.0053",
  },
  parameters: parameterDefinitions.map((parameter) => ({
    ...parameter,
    unit: "mm",
    readbackTolerance: 0.001,
    binding: bindingByParameterCode.get(parameter.parameterCode),
  })),
  namingRule: {
    pattern: "W-OD{OUTER_DIAMETER}-ID{INNER_DIAMETER}-T{THICKNESS}",
    trimTrailingZeros: true,
  },
  requiredArtifacts: ["STEP", "GLB"],
  standardModels: matrix.models.map((model) => ({
    caseId: model.caseId,
    caseKind: model.proposedCaseKind,
    expectedModelName: model.proposedModelName,
    input: toParameterValues(model.input),
    expectedReadback: toParameterValues(model.expectedReadback),
    expectedKeyDimensions: parameterDefinitions.map((parameter) => ({
      dimensionCode: parameter.parameterCode,
      value: model.expectedReadback[parameter.parameterCode],
      unit: "mm",
      tolerance: 0.001,
    })),
  })),
  invalidCases: [
    createInvalidCase(
      "washer-invalid-inner-not-positive",
      {
        INNER_DIAMETER: 0,
        OUTER_DIAMETER: 10,
        THICKNESS: 5,
      },
      "WASHER_INNER_NOT_POSITIVE",
    ),
    createInvalidCase(
      "washer-invalid-inner-equals-outer",
      {
        INNER_DIAMETER: 10,
        OUTER_DIAMETER: 10,
        THICKNESS: 5,
      },
      "WASHER_INNER_NOT_LESS_THAN_OUTER",
    ),
    createInvalidCase(
      "washer-invalid-thickness-not-positive",
      {
        INNER_DIAMETER: 5,
        OUTER_DIAMETER: 10,
        THICKNESS: 0,
      },
      "WASHER_THICKNESS_NOT_POSITIVE",
    ),
  ],
  businessApproval: {
    status: "APPROVED",
    approvedBy: matrix.businessApproval.approvedBy,
    approvedAt: matrix.businessApproval.approvedAt,
  },
};

await writeFile(
  outputPath,
  `${JSON.stringify(acceptancePackage, null, 2)}\n`,
  "utf8",
);

function assertBindingDiscovery(
  discovery,
  sourceChecksum,
  parameterDefinitions,
) {
  if (discovery.schema !== "linkfab-washer-binding-discovery.v1") {
    throw new Error("Unexpected washer binding discovery schema.");
  }
  if (discovery.workPackage !== "LF-P0-005" || discovery.mode !== "READ_ONLY") {
    throw new Error("Washer bindings must come from LF-P0-005 read-only discovery.");
  }
  if (
    discovery.sourceChecksum !== sourceChecksum ||
    discovery.workingCopyChecksum !== sourceChecksum
  ) {
    throw new Error("Washer binding discovery source checksum mismatch.");
  }
  if (
    discovery.documentType !== "PART" ||
    discovery.openError !== 0 ||
    discovery.openWarning !== 0
  ) {
    throw new Error("Washer binding discovery did not open a clean PART document.");
  }

  const configuration = discovery.configurations.find(
    (candidate) => candidate.name === discovery.activeConfiguration,
  );
  if (!configuration) {
    throw new Error("Discovered active configuration is missing.");
  }

  const bindings = new Map();
  for (const parameter of parameterDefinitions) {
    const candidates = discovery.parameterBindings.filter(
      (binding) => binding.parameterCode === parameter.parameterCode,
    );
    if (candidates.length !== 1) {
      throw new Error(
        `${parameter.parameterCode} must have exactly one discovered binding.`,
      );
    }

    const binding = candidates[0];
    const equationMatches = configuration.equations.filter(
      (equation) =>
        equation.index === binding.equationIndex &&
        equation.target === binding.equationName &&
        equation.isGlobalVariable,
    );
    if (equationMatches.length !== 1) {
      throw new Error(
        `${parameter.parameterCode} binding does not match one discovered global variable.`,
      );
    }
    if (
      binding.configuration !== configuration.name ||
      binding.targetKind !== "ROOT_DOCUMENT" ||
      binding.fieldKind !== "EQUATION"
    ) {
      throw new Error(`${parameter.parameterCode} binding target is invalid.`);
    }

    bindings.set(parameter.parameterCode, {
      targetKind: binding.targetKind,
      fieldKind: binding.fieldKind,
      configuration: binding.configuration,
      equationName: binding.equationName,
    });
  }

  if (
    new Set(
      [...bindings.values()].map((binding) => binding.equationName),
    ).size !== bindings.size
  ) {
    throw new Error("Washer parameters must use unique equation targets.");
  }

  return bindings;
}

console.log(
  JSON.stringify(
    {
      outputPath,
      sourceChecksum,
      standardModelCount: acceptancePackage.standardModels.length,
      configuration: acceptancePackage.source.configuration,
      bindingCount: bindingByParameterCode.size,
    },
    null,
    2,
  ),
);

function toParameterValues(values) {
  return parameterDefinitions.map((parameter) => ({
    parameterCode: parameter.parameterCode,
    value: values[parameter.parameterCode],
    unit: "mm",
  }));
}

function createInvalidCase(caseId, values, expectedErrorCode) {
  return {
    caseId,
    input: toParameterValues(values),
    expectedErrorCode,
  };
}

function assertConfirmedMatrix(candidate) {
  if (candidate.provenance !== "USER_PROVIDED_WORKBOOK") {
    throw new Error("Washer matrix must come from the user-provided workbook.");
  }
  if (candidate.models?.length < 20 || candidate.models.length > 50) {
    throw new Error("Washer matrix must contain 20-50 standard models.");
  }
  if (
    candidate.unit?.status !== "CONFIRMED" ||
    candidate.naming?.status !== "CONFIRMED" ||
    candidate.businessApproval?.status !== "APPROVED"
  ) {
    throw new Error("Washer matrix decisions must be approved before build.");
  }
}
