import { createHash } from "node:crypto";
import { createReadStream } from "node:fs";
import { readFile } from "node:fs/promises";
import { dirname, isAbsolute, relative, resolve } from "node:path";
import { parseArgs } from "node:util";

import {
  compareWasherReceipt,
  validateWasherAcceptancePackage,
} from "./washer-acceptance-core.mjs";

const { positionals, values } = parseArgs({
  allowPositionals: true,
  options: {
    package: {
      type: "string",
    },
    source: {
      type: "string",
    },
    receipt: {
      type: "string",
    },
    case: {
      type: "string",
    },
    "require-ready": {
      type: "boolean",
      default: false,
    },
    help: {
      type: "boolean",
      short: "h",
      default: false,
    },
  },
  strict: true,
});

if (values.help) {
  printHelp();
  process.exitCode = 0;
} else {
  const command = positionals[0];
  if (command === "validate") {
    await runValidate();
  } else if (command === "compare") {
    await runCompare();
  } else {
    printHelp();
    process.exitCode = 2;
  }
}

async function runValidate() {
  const packagePath = requirePathOption(values.package, "--package");
  const acceptancePackage = await readJson(packagePath);
  const sourcePath = resolveSourcePath(
    packagePath,
    acceptancePackage,
    values.source,
  );
  const actualSourceChecksum = await hashFileIfPresent(sourcePath);
  const result = validateWasherAcceptancePackage(acceptancePackage, {
    actualSourceChecksum,
  });

  console.log(
    JSON.stringify(
      {
        command: "validate",
        packagePath,
        sourcePath,
        ...result,
      },
      null,
      2,
    ),
  );

  if (!result.valid || (values["require-ready"] && !result.readyForComSpike)) {
    process.exitCode = 1;
  }
}

async function runCompare() {
  const packagePath = requirePathOption(values.package, "--package");
  const receiptPath = requirePathOption(values.receipt, "--receipt");
  const caseId = requireStringOption(values.case, "--case");
  const acceptancePackage = await readJson(packagePath);
  const sourcePath = resolveSourcePath(
    packagePath,
    acceptancePackage,
    values.source,
  );
  const actualSourceChecksum = await hashFileIfPresent(sourcePath);
  const validation = validateWasherAcceptancePackage(acceptancePackage, {
    actualSourceChecksum,
  });

  if (!validation.readyForComSpike) {
    console.log(
      JSON.stringify(
        {
          command: "compare",
          packagePath,
          receiptPath,
          caseId,
          validation,
          comparison: null,
        },
        null,
        2,
      ),
    );
    process.exitCode = 1;
    return;
  }

  const receipt = await readJson(receiptPath);
  const comparison = compareWasherReceipt(
    acceptancePackage,
    caseId,
    receipt,
  );

  console.log(
    JSON.stringify(
      {
        command: "compare",
        packagePath,
        receiptPath,
        caseId,
        validation,
        comparison,
      },
      null,
      2,
    ),
  );

  if (!comparison.passed) {
    process.exitCode = 1;
  }
}

function resolveSourcePath(packagePath, acceptancePackage, sourceOverride) {
  if (sourceOverride) {
    return resolve(sourceOverride);
  }

  const packageDirectory = dirname(packagePath);
  const relativeSourcePath = acceptancePackage.source?.privateRelativePath;
  if (
    typeof relativeSourcePath !== "string" ||
    isAbsolute(relativeSourcePath)
  ) {
    return undefined;
  }

  const sourcePath = resolve(packageDirectory, relativeSourcePath);
  const pathFromPackage = relative(packageDirectory, sourcePath);
  if (
    pathFromPackage === ".." ||
    pathFromPackage.startsWith(`..\\`) ||
    isAbsolute(pathFromPackage)
  ) {
    return undefined;
  }
  return sourcePath;
}

async function hashFileIfPresent(filePath) {
  if (!filePath) {
    return undefined;
  }

  return new Promise((resolveHash, rejectHash) => {
    const hash = createHash("sha256");
    const stream = createReadStream(filePath);
    stream.on("data", (chunk) => hash.update(chunk));
    stream.on("end", () => resolveHash(`sha256:${hash.digest("hex")}`));
    stream.on("error", (error) => {
      if (error.code === "ENOENT") {
        resolveHash(undefined);
      } else {
        rejectHash(error);
      }
    });
  });
}

async function readJson(filePath) {
  const content = await readFile(filePath, "utf8");
  return JSON.parse(content);
}

function requirePathOption(value, optionName) {
  return resolve(requireStringOption(value, optionName));
}

function requireStringOption(value, optionName) {
  if (!value) {
    throw new Error(`Missing required option ${optionName}.`);
  }
  return value;
}

function printHelp() {
  console.log(`LinkFab washer acceptance fixture

Usage:
  node scripts/washer-acceptance.mjs validate --package <path> [--source <path>] [--require-ready]
  node scripts/washer-acceptance.mjs compare --package <path> --case <case-id> --receipt <path> [--source <path>]

Commands:
  validate  Validate schema, model uniqueness, expected readbacks, naming, source checksum, and approval.
  compare   Compare one successful WorkerReceipt with the approved expected case.
`);
}
