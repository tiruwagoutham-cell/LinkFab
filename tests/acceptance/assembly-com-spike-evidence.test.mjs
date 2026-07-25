import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";

const evidence = JSON.parse(
  readFileSync(
    new URL(
      "../../samples/assembly/com-spike-evidence.json",
      import.meta.url,
    ),
    "utf8",
  ),
);

test("LF-P0-007 has three representative assembly cases with two runs each", () => {
  assert.equal(evidence.schema, "linkfab-assembly-com-spike-evidence.v1");
  assert.equal(evidence.workPackage, "LF-P0-007");
  assert.equal(evidence.status, "PASSED");
  assert.equal(evidence.solidWorksVersion, "33.5.0");
  assert.equal(evidence.representativeSelection, "FIRST_MIDDLE_LAST");
  assert.equal(evidence.attemptsPerCase, 2);
  assert.equal(evidence.cases.length, 3);
  assert.deepEqual(
    evidence.cases.map((assemblyCase) => assemblyCase.caseId),
    ["desk-row-002", "desk-row-018", "desk-row-033"],
  );
  assert.equal(evidence.solidWorksExitedAfterRun, true);
});

test("every run rebuilds, reads back five bindings, and exports a valid whole STEP", () => {
  for (const assemblyCase of evidence.cases) {
    assert.equal(assemblyCase.status, "CONSISTENT");
    assert.equal(assemblyCase.attempts.length, 2);
    for (const attempt of assemblyCase.attempts) {
      assert.equal(attempt.status, "SUCCEEDED");
      assert.equal(attempt.componentCount, 10);
      assert.equal(attempt.sharedSourceCount, 4);
      assert.equal(attempt.writeCount, 5);
      assert.equal(attempt.modelWriteTargetCount, 2);
      assert.deepEqual(attempt.modelWriteInvocations, {
        "desk.SLDASM|默认": 1,
        "wood.SLDPRT|默认": 1,
      });
      assert.equal(attempt.rebuildStatus, "PASSED");
      assert.equal(attempt.step.validationStatus, "VALID");
      assert.ok(attempt.step.sizeBytes > 0);
      assert.equal(attempt.step.saveError, 0);
      assert.equal(attempt.step.saveWarning, 0);
      assert.ok(
        Object.entries(assemblyCase.input).every(
          ([parameterCode, value]) =>
            attempt.rootReadbacks[parameterCode] === value,
        ),
      );
      assert.deepEqual(attempt.woodReadbacks, {
        L: assemblyCase.input.L,
        W: assemblyCase.input.W,
      });
    }
    assert.equal(
      assemblyCase.attempts[0].step.dataSha256,
      assemblyCase.attempts[1].step.dataSha256,
    );
  }
});
