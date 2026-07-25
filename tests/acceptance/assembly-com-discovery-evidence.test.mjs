import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";

const evidence = JSON.parse(
  readFileSync(
    new URL(
      "../../samples/assembly/com-discovery-mismatch.json",
      import.meta.url,
    ),
    "utf8",
  ),
);
const successfulDiscovery = JSON.parse(
  readFileSync(
    new URL(
      "../../samples/assembly/com-discovery-evidence.json",
      import.meta.url,
    ),
    "utf8",
  ),
);

test("LF-P0-007 preserves the real component mismatch without weakening the gate", () => {
  assert.equal(evidence.workPackage, "LF-P0-007");
  assert.equal(evidence.status, "FAILED_EXPECTATION_MISMATCH");
  assert.equal(evidence.sourceAndWorkingCopyChecksumsMatched, true);
  assert.equal(evidence.expectedComponentCount, 9);
  assert.equal(evidence.actualComponentCount, 10);
  assert.equal(evidence.sharedSourceCount, 4);
  assert.deepEqual(evidence.mismatches, [
    "COMPONENT_UNEXPECTED:desk-1/short-3",
  ]);
  assert.equal(evidence.solidWorksExitedAfterRun, true);
  assert.equal(evidence.nextAction, "BUSINESS_CONFIRMATION_REQUIRED");
  assert.deepEqual(evidence.businessResolution, {
    status: "CONFIRMED_AS_DESIGN_INTENT",
    confirmedComponentCount: 10,
    confirmedShortInstanceCount: 3,
    confirmedAt: "2026-07-25T15:24:50+08:00",
  });
});

test("the real discovery uniquely identifies root L W H bindings", () => {
  assert.deepEqual(
    evidence.rootBindingCandidates.map((binding) => ({
      parameterCode: binding.parameterCode,
      equationIndex: binding.equationIndex,
      equationName: binding.equationName,
      isGlobalVariable: binding.isGlobalVariable,
    })),
    [
      {
        parameterCode: "L",
        equationIndex: 0,
        equationName: '"L"',
        isGlobalVariable: true,
      },
      {
        parameterCode: "W",
        equationIndex: 1,
        equationName: '"W"',
        isGlobalVariable: true,
      },
      {
        parameterCode: "H",
        equationIndex: 2,
        equationName: '"H"',
        isGlobalVariable: true,
      },
    ],
  );
  assert.equal(
    evidence.actualComponents.filter(
      (component) => component.sourceRelativePath === "short.SLDPRT",
    ).length,
    3,
  );
});

test("the corrected ten-component baseline passes a second real discovery", () => {
  assert.equal(successfulDiscovery.workPackage, "LF-P0-007");
  assert.equal(successfulDiscovery.status, "PASSED");
  assert.equal(successfulDiscovery.componentCount, 10);
  assert.equal(successfulDiscovery.sharedSourceCount, 4);
  assert.deepEqual(successfulDiscovery.mismatches, []);
  assert.equal(
    successfulDiscovery.sourceAndWorkingCopyChecksumsMatched,
    true,
  );
  assert.equal(successfulDiscovery.solidWorksExitedAfterRun, true);
  assert.deepEqual(
    successfulDiscovery.rootBindings.map((binding) => binding.parameterCode),
    ["L", "W", "H"],
  );
});
