import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";

const plan = readJson(
  new URL("../../samples/assembly/com-spike-plan.json", import.meta.url),
);
const acceptancePackage = readJson(
  new URL("../../samples/assembly/acceptance-package.json", import.meta.url),
);
const modelMatrix = readJson(
  new URL("../../samples/assembly/model-matrix.json", import.meta.url),
);

test("the LF-P0-007 spike plan binds every business parameter explicitly", () => {
  assert.equal(plan.schema, "linkfab-assembly-com-spike-plan.v1");
  assert.equal(plan.workPackage, "LF-P0-007");
  assert.equal(plan.acceptancePackageId, acceptancePackage.packageId);
  assert.equal(plan.readbackToleranceMm, 0.001);
  assert.equal(plan.representativeSelection, "FIRST_MIDDLE_LAST");
  assert.equal(plan.attemptsPerCase, 2);

  const expectedBindings = [
    ["L", "ROOT_ASSEMBLY", "desk.SLDASM", '"L"'],
    ["W", "ROOT_ASSEMBLY", "desk.SLDASM", '"W"'],
    ["H", "ROOT_ASSEMBLY", "desk.SLDASM", '"H"'],
    ["L", "SHARED_SOURCE", "wood.SLDPRT", '"L"'],
    ["W", "SHARED_SOURCE", "wood.SLDPRT", '"W"'],
  ];
  assert.deepEqual(
    plan.bindings.map((binding) => [
      binding.parameterCode,
      binding.scope,
      binding.sourceRelativePath,
      binding.equationName,
    ]),
    expectedBindings,
  );
  assert.ok(
    plan.bindings.every(
      (binding) => binding.referencedConfiguration === "默认",
    ),
  );
});

test("all 32 assembly cases produce deterministic safe artifact names", () => {
  assert.deepEqual(modelMatrix.parameterCodes, ["L", "W", "H"]);
  assert.equal(modelMatrix.models.length, 32);

  for (const model of modelMatrix.models) {
    const artifactName = renderArtifactName(
      plan.artifactNamePattern,
      model.input,
    );
    assert.match(artifactName, /^[A-Za-z0-9._-]+$/);
    assert.equal(artifactName, `desk-L${model.input.L}-W${model.input.W}-H${model.input.H}`);
  }
});

test("representative selection covers the first, middle, and last cases", () => {
  const representatives = [
    modelMatrix.models[0],
    modelMatrix.models[Math.floor(modelMatrix.models.length / 2)],
    modelMatrix.models.at(-1),
  ];
  assert.deepEqual(
    representatives.map((model) => model.caseId),
    ["desk-row-002", "desk-row-018", "desk-row-033"],
  );
});

function renderArtifactName(pattern, input) {
  return Object.entries(input).reduce(
    (result, [parameterCode, value]) =>
      result.replaceAll(`{${parameterCode}}`, String(value)),
    pattern,
  );
}

function readJson(url) {
  return JSON.parse(readFileSync(url, "utf8"));
}
