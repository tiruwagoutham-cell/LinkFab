import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { readFile, writeFile } from "node:fs/promises";
import { dirname, relative, resolve } from "node:path";
import { fileURLToPath } from "node:url";

import { compareWasherReceipt } from "./washer-acceptance-core.mjs";

const repositoryRoot = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const options = parseOptions(process.argv.slice(2));
const packagePath = resolve(
  repositoryRoot,
  requireOption(options, "package"),
);
const workRoot = resolve(
  repositoryRoot,
  requireOption(options, "work-root"),
);
const runnerPath = resolve(
  repositoryRoot,
  "services/sw-worker-runner/LinkFab.SwWorker.Runner/bin/Release/net8.0-windows/LinkFab.SwWorker.Runner.exe",
);
const acceptancePackage = JSON.parse(await readFile(packagePath, "utf8"));
const representativeCases = selectRepresentativeCases(
  acceptancePackage.standardModels,
);
const caseSummaries = [];

for (const acceptanceCase of representativeCases) {
  const attempts = [];
  for (const attempt of [1, 2]) {
    const receiptPath = resolve(
      workRoot,
      "receipts",
      `${acceptanceCase.caseId}-attempt-${String(attempt).padStart(3, "0")}.json`,
    );
    console.log(
      `Running ${acceptanceCase.caseId} attempt ${attempt} of 2...`,
    );
    const result = spawnSync(
      runnerPath,
      [
        "run-case",
        "--package",
        packagePath,
        "--case-id",
        acceptanceCase.caseId,
        "--attempt",
        String(attempt),
        "--work-root",
        workRoot,
        "--receipt",
        receiptPath,
      ],
      {
        cwd: repositoryRoot,
        encoding: "utf8",
        stdio: "inherit",
        windowsHide: true,
      },
    );
    if (result.error) {
      throw result.error;
    }
    if (result.status !== 0) {
      throw new Error(
        `${acceptanceCase.caseId} attempt ${attempt} exited with ${result.status}.`,
      );
    }

    const receipt = JSON.parse(await readFile(receiptPath, "utf8"));
    const comparison = compareWasherReceipt(
      acceptancePackage,
      acceptanceCase.caseId,
      receipt,
      {
        requiredArtifacts: ["STEP"],
      },
    );
    assert.deepEqual(
      comparison,
      {
        passed: true,
        mismatches: [],
      },
      `${acceptanceCase.caseId} attempt ${attempt} failed acceptance comparison.`,
    );
    attempts.push(summarizeAttempt(receipt, receiptPath));
  }

  assertAttemptsEquivalent(acceptanceCase.caseId, attempts[0], attempts[1]);
  caseSummaries.push({
    caseId: acceptanceCase.caseId,
    expectedModelName: acceptanceCase.expectedModelName,
    status: "CONSISTENT",
    attempts,
  });
  console.log(`${acceptanceCase.caseId} attempts are consistent.`);
}

const summary = {
  schema: "linkfab-sw-part-spike-summary.v1",
  workPackage: "LF-P0-005",
  completedAt: new Date().toISOString(),
  sourceChecksum: acceptancePackage.source.checksum,
  representativeSelection: "FIRST_MIDDLE_LAST",
  attemptsPerCase: 2,
  status: "PASSED",
  cases: caseSummaries,
};
const summaryPath = resolve(workRoot, "spike-summary.json");
await writeFile(summaryPath, `${JSON.stringify(summary, null, 2)}\n`, "utf8");
console.log(
  JSON.stringify(
    {
      status: summary.status,
      caseCount: summary.cases.length,
      attemptCount: summary.cases.length * summary.attemptsPerCase,
      summaryPath,
    },
    null,
    2,
  ),
);

function parseOptions(args) {
  if (args.length % 2 !== 0) {
    throw new Error("Every option must have a value.");
  }

  const parsed = new Map();
  for (let index = 0; index < args.length; index += 2) {
    const option = args[index];
    if (!option.startsWith("--") || option.length === 2) {
      throw new Error(`Invalid option: ${option}`);
    }
    if (parsed.has(option.slice(2))) {
      throw new Error(`Duplicate option: ${option}`);
    }
    parsed.set(option.slice(2), args[index + 1]);
  }

  const allowed = new Set(["package", "work-root"]);
  for (const option of parsed.keys()) {
    if (!allowed.has(option)) {
      throw new Error(`Unknown option: --${option}`);
    }
  }

  return parsed;
}

function requireOption(options, name) {
  const value = options.get(name);
  if (!value) {
    throw new Error(`Missing required option: --${name}`);
  }
  return value;
}

function selectRepresentativeCases(standardModels) {
  if (!Array.isArray(standardModels) || standardModels.length < 3) {
    throw new Error("At least three standard models are required.");
  }
  return [
    standardModels[0],
    standardModels[Math.floor(standardModels.length / 2)],
    standardModels.at(-1),
  ];
}

function summarizeAttempt(receipt, receiptPath) {
  const stepArtifact = receipt.artifacts.find(
    (artifact) =>
      artifact.type === "STEP" &&
      artifact.validation?.status === "VALID",
  );
  assert.ok(stepArtifact, "A valid STEP artifact is required.");

  return {
    attempt: receipt.attempt,
    runId: receipt.runId,
    receiptPath: relative(repositoryRoot, receiptPath).replaceAll("\\", "/"),
    startedAt: receipt.startedAt,
    completedAt: receipt.completedAt,
    modelName: receipt.resolvedModelName,
    readbacks: Object.fromEntries(
      receipt.writes.map((write) => [
        write.parameterCode,
        write.readbackValue,
      ]),
    ),
    step: {
      fileName: stepArtifact.fileName,
      sizeBytes: stepArtifact.sizeBytes,
      sha256: stepArtifact.sha256,
      dataSha256: stepArtifact.dataSha256,
      saveError: stepArtifact.saveError,
      saveWarning: stepArtifact.saveWarning,
    },
  };
}

function assertAttemptsEquivalent(caseId, first, second) {
  assert.equal(second.modelName, first.modelName, `${caseId} model name drift.`);
  assert.deepEqual(
    second.readbacks,
    first.readbacks,
    `${caseId} readback drift.`,
  );
  assert.equal(
    second.step.dataSha256,
    first.step.dataSha256,
    `${caseId} STEP DATA drift.`,
  );
  assert.equal(first.step.saveError, 0, `${caseId} first STEP save error.`);
  assert.equal(second.step.saveError, 0, `${caseId} second STEP save error.`);
  assert.equal(first.step.saveWarning, 0, `${caseId} first STEP save warning.`);
  assert.equal(
    second.step.saveWarning,
    0,
    `${caseId} second STEP save warning.`,
  );
}
