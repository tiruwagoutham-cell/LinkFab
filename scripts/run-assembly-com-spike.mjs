import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { readFile, writeFile } from "node:fs/promises";
import { dirname, relative, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const repositoryRoot = resolve(
  dirname(fileURLToPath(import.meta.url)),
  "..",
);
const options = parseOptions(process.argv.slice(2));
const packagePath = resolve(
  repositoryRoot,
  options.get("package") ??
    "samples/assembly/acceptance-package.json",
);
const packageRoot = resolve(
  repositoryRoot,
  options.get("package-root") ?? "装配体",
);
const spikePlanPath = resolve(
  repositoryRoot,
  options.get("spike-plan") ??
    "samples/assembly/com-spike-plan.json",
);
const spikePlan = JSON.parse(await readFile(spikePlanPath, "utf8"));
const matrixPath = resolve(
  repositoryRoot,
  options.get("matrix") ?? spikePlan.modelMatrixRelativePath,
);
const workRoot = resolve(
  repositoryRoot,
  requireOption(options, "work-root"),
);
const modelMatrix = JSON.parse(await readFile(matrixPath, "utf8"));
const runnerPath = resolve(
  repositoryRoot,
  "services/sw-worker-runner/LinkFab.SwWorker.Runner/bin/Release/net8.0-windows/LinkFab.SwWorker.Runner.exe",
);
const representativeCases = selectRepresentativeCases(modelMatrix.models);
const caseSummaries = [];

for (const assemblyCase of representativeCases) {
  const attempts = [];
  for (let attempt = 1; attempt <= spikePlan.attemptsPerCase; attempt += 1) {
    const receiptPath = resolve(
      workRoot,
      "receipts",
      `${assemblyCase.caseId}-attempt-${String(attempt).padStart(3, "0")}.json`,
    );
    console.log(
      `Running ${assemblyCase.caseId} attempt ${attempt} of ${spikePlan.attemptsPerCase}...`,
    );
    const result = spawnSync(
      runnerPath,
      [
        "run-assembly-case",
        "--package",
        packagePath,
        "--package-root",
        packageRoot,
        "--spike-plan",
        spikePlanPath,
        "--matrix",
        matrixPath,
        "--case-id",
        assemblyCase.caseId,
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
        `${assemblyCase.caseId} attempt ${attempt} exited with ${result.status}.`,
      );
    }

    const receipt = JSON.parse(await readFile(receiptPath, "utf8"));
    validateReceipt(
      receipt,
      assemblyCase,
      attempt,
      spikePlan,
    );
    attempts.push(summarizeAttempt(receipt, receiptPath));
  }

  assertAttemptsEquivalent(
    assemblyCase.caseId,
    attempts[0],
    attempts[1],
  );
  caseSummaries.push({
    caseId: assemblyCase.caseId,
    artifactName: attempts[0].artifactName,
    status: "CONSISTENT",
    attempts,
  });
  console.log(`${assemblyCase.caseId} attempts are consistent.`);
}

const summary = {
  schema: "linkfab-sw-assembly-spike-summary.v1",
  workPackage: "LF-P0-007",
  completedAt: new Date().toISOString(),
  representativeSelection: spikePlan.representativeSelection,
  attemptsPerCase: spikePlan.attemptsPerCase,
  status: "PASSED",
  cases: caseSummaries,
};
const summaryPath = resolve(workRoot, "spike-summary.json");
await writeFile(
  summaryPath,
  `${JSON.stringify(summary, null, 2)}\n`,
  "utf8",
);
console.log(
  JSON.stringify(
    {
      status: summary.status,
      caseCount: summary.cases.length,
      attemptCount:
        summary.cases.length * summary.attemptsPerCase,
      summaryPath,
    },
    null,
    2,
  ),
);

function validateReceipt(
  receipt,
  assemblyCase,
  attempt,
  plan,
) {
  assert.equal(
    receipt.schema,
    "linkfab-sw-assembly-spike-receipt.v1",
  );
  assert.equal(receipt.workPackage, "LF-P0-007");
  assert.equal(receipt.caseId, assemblyCase.caseId);
  assert.equal(receipt.attempt, attempt);
  assert.equal(receipt.status, "SUCCEEDED");
  assert.equal(receipt.finalStage, "COMPLETE");
  assert.equal(receipt.rootConfiguration, "默认");
  assert.deepEqual(receipt.inputs, assemblyCase.input);
  assert.equal(receipt.comparison.status, "PASSED");
  assert.deepEqual(receipt.comparison.mismatches, []);
  assert.equal(receipt.componentCount, 10);
  assert.equal(receipt.sharedSourceCount, 4);
  assert.equal(receipt.files.length, 6);
  for (const file of receipt.files) {
    assert.equal(
      file.workingCopyChecksum,
      file.sourceChecksum,
      `Working copy drifted: ${file.relativePath}`,
    );
  }

  assert.equal(receipt.writes.length, plan.bindings.length);
  for (const binding of plan.bindings) {
    const write = receipt.writes.find(
      (candidate) =>
        candidate.parameterCode === binding.parameterCode &&
        candidate.scope === binding.scope &&
        candidate.sourceRelativePath ===
          binding.sourceRelativePath &&
        candidate.referencedConfiguration ===
          binding.referencedConfiguration &&
        candidate.equationName === binding.equationName,
    );
    assert.ok(
      write,
      `Missing write: ${binding.scope}|${binding.sourceRelativePath}|${binding.parameterCode}`,
    );
    assert.equal(write.status, "APPLIED");
    assert.equal(write.unit, "mm");
    assert.equal(
      write.requestedValue,
      assemblyCase.input[binding.parameterCode],
    );
    assert.ok(
      Math.abs(write.readbackValue - write.requestedValue) <=
        plan.readbackToleranceMm,
    );
  }

  assert.equal(receipt.modelMutations.length, 2);
  assert.ok(
    receipt.modelMutations.every(
      (mutation) =>
        mutation.writeInvocationCount === 1 &&
        mutation.rebuildStatus === "PASSED" &&
        mutation.saveStatus === "SAVED" &&
        mutation.saveError === 0,
    ),
  );
  const woodMutation = receipt.modelMutations.find(
    (mutation) =>
      mutation.scope === "SHARED_SOURCE" &&
      mutation.sourceRelativePath === "wood.SLDPRT",
  );
  assert.deepEqual(woodMutation?.instancePaths, ["desk-1/wood-1"]);
  assert.deepEqual(woodMutation?.parameterCodes, ["L", "W"]);

  assert.equal(receipt.rebuild.status, "PASSED");
  assert.equal(receipt.rebuild.method, "ForceRebuild3(false)");
  assert.deepEqual(receipt.errors, []);
  const stepArtifact = receipt.artifacts.find(
    (artifact) =>
      artifact.type === "STEP" &&
      artifact.validation?.status === "VALID",
  );
  assert.ok(stepArtifact);
  assert.ok(stepArtifact.sizeBytes > 0);
  assert.equal(stepArtifact.saveError, 0);
  assert.equal(stepArtifact.saveWarning, 0);
}

function summarizeAttempt(receipt, receiptPath) {
  const stepArtifact = receipt.artifacts.find(
    (artifact) => artifact.type === "STEP",
  );
  return {
    attempt: receipt.attempt,
    runId: receipt.runId,
    receiptPath: relative(repositoryRoot, receiptPath).replaceAll("\\", "/"),
    startedAt: receipt.startedAt,
    completedAt: receipt.completedAt,
    artifactName: receipt.artifactName,
    readbacks: Object.fromEntries(
      receipt.writes.map((write) => [
        [
          write.scope,
          write.sourceRelativePath,
          write.parameterCode,
        ].join("|"),
        write.readbackValue,
      ]),
    ),
    modelWriteTargets: receipt.modelMutations.map((mutation) => ({
      scope: mutation.scope,
      sourceRelativePath: mutation.sourceRelativePath,
      referencedConfiguration: mutation.referencedConfiguration,
      writeInvocationCount: mutation.writeInvocationCount,
    })),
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
  assert.equal(
    second.artifactName,
    first.artifactName,
    `${caseId} artifact name drift.`,
  );
  assert.deepEqual(
    second.readbacks,
    first.readbacks,
    `${caseId} readback drift.`,
  );
  assert.deepEqual(
    second.modelWriteTargets,
    first.modelWriteTargets,
    `${caseId} model write target drift.`,
  );
  assert.equal(
    second.step.dataSha256,
    first.step.dataSha256,
    `${caseId} STEP DATA drift.`,
  );
}

function selectRepresentativeCases(models) {
  if (!Array.isArray(models) || models.length < 3) {
    throw new Error("At least three assembly cases are required.");
  }
  return [
    models[0],
    models[Math.floor(models.length / 2)],
    models.at(-1),
  ];
}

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

  const allowed = new Set([
    "package",
    "package-root",
    "spike-plan",
    "matrix",
    "work-root",
  ]);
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
