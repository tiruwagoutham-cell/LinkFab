import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { readFile } from "node:fs/promises";
import { dirname, resolve } from "node:path";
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
const workRoot = resolve(
  repositoryRoot,
  requireOption(options, "work-root"),
);
const runId =
  options.get("run-id") ??
  `assembly-discovery-${new Date()
    .toISOString()
    .replaceAll(/[-:.]/g, "")}`;
const receiptPath = resolve(
  workRoot,
  "receipts",
  `${runId}.json`,
);
const runnerPath = resolve(
  repositoryRoot,
  "services/sw-worker-runner/LinkFab.SwWorker.Runner/bin/Release/net8.0-windows/LinkFab.SwWorker.Runner.exe",
);

const result = spawnSync(
  runnerPath,
  [
    "discover-assembly",
    "--package",
    packagePath,
    "--package-root",
    packageRoot,
    "--work-root",
    workRoot,
    "--output",
    receiptPath,
    "--run-id",
    runId,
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
  throw new Error(`Assembly discovery exited with ${result.status}.`);
}

const receipt = JSON.parse(await readFile(receiptPath, "utf8"));
assert.equal(receipt.schema, "linkfab-sw-assembly-discovery.v1");
assert.equal(receipt.workPackage, "LF-P0-007");
assert.equal(receipt.status, "PASSED");
assert.deepEqual(receipt.errors, []);
assert.equal(receipt.comparison.status, "PASSED");
assert.deepEqual(receipt.comparison.mismatches, []);
assert.ok(receipt.components.length > 0);
assert.ok(receipt.sharedSources.length > 0);
for (const file of receipt.files) {
  assert.equal(
    file.workingCopyChecksum,
    file.sourceChecksum,
    `Working copy drifted: ${file.relativePath}`,
  );
}

console.log(
  JSON.stringify(
    {
      status: receipt.status,
      runId,
      componentCount: receipt.components.length,
      sharedSourceCount: receipt.sharedSources.length,
      rootEquationCount: receipt.rootEquations.length,
      receiptPath,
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

  const allowed = new Set([
    "package",
    "package-root",
    "work-root",
    "run-id",
  ]);
  for (const option of parsed.keys()) {
    if (!allowed.has(option)) {
      throw new Error(`Unknown option: --${option}`);
    }
  }
  return parsed;
}

function requireOption(parsedOptions, name) {
  const value = parsedOptions.get(name);
  if (!value) {
    throw new Error(`Missing required option: --${name}`);
  }
  return value;
}
