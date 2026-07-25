import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";

import {
  validateAssemblyAcceptancePackage,
} from "../../scripts/assembly-acceptance-core.mjs";

const checksums = {
  root: `sha256:${"a".repeat(64)}`,
  leg: `sha256:${"b".repeat(64)}`,
  long: `sha256:${"c".repeat(64)}`,
  short: `sha256:${"d".repeat(64)}`,
  wood: `sha256:${"e".repeat(64)}`,
  matrix: `sha256:${"f".repeat(64)}`,
};
const repositoryPackage = readJson(
  new URL("../../samples/assembly/acceptance-package.json", import.meta.url),
);
const repositoryMatrix = readJson(
  new URL("../../samples/assembly/model-matrix.json", import.meta.url),
);
const repositoryAudit = readJson(
  new URL("../../samples/assembly/dependency-audit.json", import.meta.url),
);

test("a confirmed Pack and Go expectation is ready for the assembly COM spike", () => {
  const acceptancePackage = createAcceptancePackage();
  const result = validateAssemblyAcceptancePackage(acceptancePackage, {
    actualFiles: acceptancePackage.files,
  });

  assert.deepEqual(result.errors, []);
  assert.deepEqual(result.blockers, []);
  assert.deepEqual(result.missingDependencies, []);
  assert.deepEqual(result.unexpectedCadFiles, []);
  assert.equal(result.valid, true);
  assert.equal(result.readyForComSpike, true);
  assert.equal(result.componentInstanceCount, 10);
  assert.equal(result.sharedSourceCount, 4);
});

test("missing expected dependencies are actively reported with a stable code", () => {
  const acceptancePackage = createAcceptancePackage();
  const actualFiles = acceptancePackage.files.filter(
    (file) => file.relativePath !== "leg.SLDPRT",
  );
  const result = validateAssemblyAcceptancePackage(acceptancePackage, {
    actualFiles,
  });

  assert.equal(result.valid, false);
  assert.equal(result.readyForComSpike, false);
  assert.deepEqual(result.missingDependencies, ["leg.SLDPRT"]);
  assert.match(
    result.errors.join("\n"),
    /ASSEMBLY_DEPENDENCY_MISSING:leg\.SLDPRT/,
  );
});

test("unexpected CAD files and checksum drift make the package incomplete", () => {
  const acceptancePackage = createAcceptancePackage();
  const actualFiles = acceptancePackage.files.map((file) => ({ ...file }));
  actualFiles.find((file) => file.relativePath === "wood.SLDPRT").checksum =
    checksums.root;
  actualFiles.push({
    relativePath: "orphan.SLDPRT",
    documentType: "PART",
    sizeBytes: 99,
    checksum: checksums.root,
  });

  const result = validateAssemblyAcceptancePackage(acceptancePackage, {
    actualFiles,
  });

  assert.equal(result.valid, false);
  assert.match(
    result.errors.join("\n"),
    /PACKAGE_FILE_CHECKSUM_MISMATCH:wood\.SLDPRT/,
  );
  assert.deepEqual(result.unexpectedCadFiles, ["orphan.SLDPRT"]);
});

test("repeated instances stay visible while shared source counts are exact", () => {
  const acceptancePackage = createAcceptancePackage();
  acceptancePackage.assemblyExpectation.sharedSources.find(
    (source) => source.sourceRelativePath === "leg.SLDPRT",
  ).expectedInstanceCount = 3;
  acceptancePackage.assemblyExpectation.components[1].instancePath =
    acceptancePackage.assemblyExpectation.components[0].instancePath;

  const result = validateAssemblyAcceptancePackage(acceptancePackage, {
    actualFiles: acceptancePackage.files,
  });

  assert.equal(result.valid, false);
  assert.match(result.errors.join("\n"), /DUPLICATE_COMPONENT_INSTANCE_PATH/);
  assert.match(
    result.errors.join("\n"),
    /SHARED_SOURCE_INSTANCE_COUNT_MISMATCH:leg\.SLDPRT\|默认/,
  );
});

test("configuration participates in shared source identity", () => {
  const acceptancePackage = createAcceptancePackage();
  acceptancePackage.assemblyExpectation.components[0]
    .sharedSourceIdentity.referencedConfiguration = "Large";

  const result = validateAssemblyAcceptancePackage(acceptancePackage, {
    actualFiles: acceptancePackage.files,
  });

  assert.equal(result.valid, false);
  assert.match(
    result.errors.join("\n"),
    /COMPONENT_SHARED_SOURCE_NOT_DECLARED:desk-1\/leg-1:leg\.SLDPRT\|Large/,
  );
});

test("suppressed and lightweight states are preserved and must be coherent", () => {
  const acceptancePackage = createAcceptancePackage();
  acceptancePackage.assemblyExpectation.components[0].suppressionState =
    "LIGHTWEIGHT";
  acceptancePackage.assemblyExpectation.components[0].isLightweight = false;

  const result = validateAssemblyAcceptancePackage(acceptancePackage, {
    actualFiles: acceptancePackage.files,
  });

  assert.equal(result.valid, false);
  assert.match(
    result.errors.join("\n"),
    /COMPONENT_LIGHTWEIGHT_STATE_MISMATCH:desk-1\/leg-1/,
  );
});

test("unconfirmed expectations stay valid but cannot enter LF-P0-007", () => {
  const acceptancePackage = createAcceptancePackage({
    approvalStatus: "NOT_REVIEWED",
  });
  const result = validateAssemblyAcceptancePackage(acceptancePackage, {
    actualFiles: acceptancePackage.files,
  });

  assert.equal(result.valid, true);
  assert.equal(result.readyForComSpike, false);
  assert.deepEqual(result.errors, []);
  assert.deepEqual(result.blockers, ["BUSINESS_APPROVAL_REQUIRED"]);
});

test("the approved repository desk package still requires live file verification", () => {
  const result = validateAssemblyAcceptancePackage(repositoryPackage);

  assert.equal(result.valid, true);
  assert.equal(result.readyForComSpike, false);
  assert.deepEqual(result.errors, []);
  assert.deepEqual(result.blockers, ["PACKAGE_FILES_NOT_VERIFIED"]);
  assert.equal(result.componentInstanceCount, 10);
  assert.equal(result.sharedSourceCount, 4);
  assert.equal(repositoryPackage.businessApproval.status, "APPROVED");
  assert.equal(repositoryPackage.businessApproval.approvedBy, "business-owner");
});

test("the normalized model matrix preserves all 32 workbook rows", () => {
  assert.equal(repositoryMatrix.provenance, "USER_PROVIDED_WORKBOOK");
  assert.deepEqual(repositoryMatrix.parameterCodes, ["L", "W", "H"]);
  assert.equal(repositoryMatrix.unit, "mm");
  assert.equal(repositoryMatrix.models.length, 32);
  assert.equal(new Set(repositoryMatrix.models.map((model) => model.caseId)).size, 32);
  assert.deepEqual(repositoryMatrix.models[0].input, {
    L: 100,
    W: 50,
    H: 50,
  });
  assert.deepEqual(repositoryMatrix.models.at(-1).input, {
    L: 3200,
    W: 1600,
    H: 1600,
  });
  for (const model of repositoryMatrix.models) {
    assert.equal(model.input.W, model.input.L / 2);
    assert.equal(model.input.H, model.input.L / 2);
  }
});

test("the dependency audit records a clean file check without claiming COM discovery", () => {
  assert.equal(repositoryAudit.workPackage, "LF-P0-006");
  assert.equal(repositoryAudit.checksumsVerified, true);
  assert.deepEqual(repositoryAudit.errors, []);
  assert.deepEqual(repositoryAudit.missingDependencies, []);
  assert.deepEqual(repositoryAudit.unexpectedCadFiles, []);
  assert.deepEqual(repositoryAudit.blockers, []);
  assert.equal(repositoryAudit.readyForComSpike, true);
  assert.equal(repositoryAudit.scopeBoundary.solidWorksStarted, false);
  assert.equal(repositoryAudit.scopeBoundary.comAutomationUsed, false);
  assert.equal(
    repositoryAudit.scopeBoundary.internalReferenceDiscovery,
    "DEFERRED_TO_LF-P0-007",
  );
});

function createAcceptancePackage(options = {}) {
  const approvalStatus = options.approvalStatus ?? "APPROVED";
  const files = [
    createFile("desk.SLDASM", "ASSEMBLY", 100, checksums.root),
    createFile("leg.SLDPRT", "PART", 101, checksums.leg),
    createFile("long.SLDPRT", "PART", 102, checksums.long),
    createFile("short.SLDPRT", "PART", 103, checksums.short),
    createFile("wood.SLDPRT", "PART", 104, checksums.wood),
    createFile("型号表.xlsx", "MODEL_MATRIX", 105, checksums.matrix),
  ];
  const componentCounts = {
    "leg.SLDPRT": 4,
    "long.SLDPRT": 2,
    "short.SLDPRT": 3,
    "wood.SLDPRT": 1,
  };
  const components = Object.entries(componentCounts).flatMap(
    ([sourceRelativePath, count]) =>
      Array.from({ length: count }, (_, index) =>
        createComponent(sourceRelativePath, index + 1),
      ),
  );

  return {
    schema: "linkfab-assembly-acceptance.v1",
    packageId: "desk-assembly-acceptance-001",
    workPackage: "LF-P0-006",
    provenance: "USER_PROVIDED_PACK_AND_GO",
    source: {
      packageRelativePath: "装配体",
      rootAssemblyRelativePath: "desk.SLDASM",
      modelMatrixRelativePath: "型号表.xlsx",
      solidWorksVersion: "33.5.0.0053",
    },
    files,
    parameterMatrix: {
      unit: "mm",
      sourceSheet: "Sheet1",
      sourceRange: "A1:C33",
      parameterCodes: ["L", "W", "H"],
      modelCount: 32,
    },
    assemblyExpectation: {
      root: {
        instancePath: "desk-1",
        displayName: "desk-1",
        sourceRelativePath: "desk.SLDASM",
        referencedConfiguration: "默认",
      },
      expectedInstanceCount: 10,
      components,
      sharedSources: Object.entries(componentCounts).map(
        ([sourceRelativePath, expectedInstanceCount]) => ({
          sourceRelativePath,
          referencedConfiguration: "默认",
          expectedInstanceCount,
        }),
      ),
    },
    missingReferencePolicy: {
      errorCode: "ASSEMBLY_DEPENDENCY_MISSING",
      blocksComSpike: true,
    },
    businessApproval: {
      status: approvalStatus,
      approvedBy: approvalStatus === "APPROVED" ? "business-owner" : null,
      approvedAt:
        approvalStatus === "APPROVED" ? "2026-07-25T06:00:00Z" : null,
    },
  };
}

function createFile(relativePath, documentType, sizeBytes, checksum) {
  return {
    relativePath,
    documentType,
    sizeBytes,
    checksum,
  };
}

function createComponent(sourceRelativePath, instanceNumber) {
  const sourceName = sourceRelativePath.replace(/\.SLDPRT$/i, "");
  const displayName = `${sourceName}-${instanceNumber}`;

  return {
    instancePath: `desk-1/${displayName}`,
    displayName,
    documentType: "PART",
    referencedConfiguration: "默认",
    suppressionState: "RESOLVED",
    isLightweight: false,
    isVirtual: false,
    sharedSourceIdentity: {
      sourceRelativePath,
      referencedConfiguration: "默认",
    },
  };
}

function readJson(url) {
  return JSON.parse(readFileSync(url, "utf8"));
}
