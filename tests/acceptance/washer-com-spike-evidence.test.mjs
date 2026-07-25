import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";

const repositoryRoot = resolve(dirname(fileURLToPath(import.meta.url)), "../..");
const sampleRoot = resolve(repositoryRoot, "samples/part-washer");
const evidencePath = resolve(sampleRoot, "com-spike-evidence.json");
const acceptancePath = resolve(sampleRoot, "acceptance-package.json");

test("LF-P0-005 evidence preserves three representative double runs", async () => {
  const evidence = JSON.parse(await readFile(evidencePath, "utf8"));
  const acceptancePackage = JSON.parse(
    await readFile(acceptancePath, "utf8"),
  );
  const representativeCases = [
    acceptancePackage.standardModels[0],
    acceptancePackage.standardModels[
      Math.floor(acceptancePackage.standardModels.length / 2)
    ],
    acceptancePackage.standardModels.at(-1),
  ];

  assert.equal(evidence.schema, "linkfab-sw-part-spike-evidence.v1");
  assert.equal(evidence.workPackage, "LF-P0-005");
  assert.equal(evidence.status, "PASSED");
  assert.equal(evidence.environment.runnerArchitecture, "win-x64");
  assert.equal(evidence.environment.apartmentState, "STA");
  assert.equal(evidence.environment.solidWorksVersion, "33.5.0.0053");
  assert.equal(
    evidence.sourceChecksum,
    acceptancePackage.source.checksum,
  );
  assert.equal(evidence.representativeSelection, "FIRST_MIDDLE_LAST");
  assert.equal(evidence.attemptsPerCase, 2);
  assert.deepEqual(
    evidence.cases.map((candidate) => candidate.caseId),
    representativeCases.map((candidate) => candidate.caseId),
  );

  for (const [index, evidenceCase] of evidence.cases.entries()) {
    const acceptanceCase = representativeCases[index];
    const expectedReadbacks = Object.fromEntries(
      acceptanceCase.expectedReadback.map((value) => [
        value.parameterCode,
        value.value,
      ]),
    );

    assert.equal(evidenceCase.status, "CONSISTENT");
    assert.equal(evidenceCase.attempts.length, 2);
    assert.equal(
      evidenceCase.normalizedStepDataSha256,
      evidenceCase.attempts[0].step.dataSha256,
    );
    for (const attempt of evidenceCase.attempts) {
      assert.equal(attempt.status, "SUCCEEDED");
      assert.equal(attempt.rebuildStatus, "PASSED");
      assert.deepEqual(attempt.readbacks, expectedReadbacks);
      assert.ok(attempt.step.sizeBytes > 0);
      assert.match(attempt.step.sha256, /^sha256:[a-f0-9]{64}$/);
      assert.equal(
        attempt.step.dataSha256,
        evidenceCase.normalizedStepDataSha256,
      );
      assert.equal(attempt.step.saveError, 0);
      assert.equal(attempt.step.saveWarning, 0);
    }
  }
});
