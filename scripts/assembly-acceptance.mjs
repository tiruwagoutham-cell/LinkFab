import { createHash } from "node:crypto";
import { readdir, readFile, stat } from "node:fs/promises";
import { dirname, extname, relative, resolve } from "node:path";
import { fileURLToPath } from "node:url";

import {
  validateAssemblyAcceptancePackage,
} from "./assembly-acceptance-core.mjs";

const repositoryRoot = resolve(
  dirname(fileURLToPath(import.meta.url)),
  "..",
);
const [command = "validate", packageArgument] = process.argv.slice(2);

if (command !== "validate") {
  throw new Error(`Unknown assembly acceptance command: ${command}`);
}

const packagePath = resolve(
  repositoryRoot,
  packageArgument ?? "samples/assembly/acceptance-package.json",
);
const acceptancePackage = JSON.parse(await readFile(packagePath, "utf8"));
const packageRoot = resolve(
  repositoryRoot,
  acceptancePackage.source.packageRelativePath,
);
const actualFiles = await readActualFiles(packageRoot);
const result = validateAssemblyAcceptancePackage(acceptancePackage, {
  actualFiles,
});

console.log(
  JSON.stringify(
    {
      packagePath,
      packageRoot,
      ...result,
    },
    null,
    2,
  ),
);

if (!result.valid) {
  process.exitCode = 1;
} else if (
  process.argv.includes("--require-ready") &&
  !result.readyForComSpike
) {
  process.exitCode = 2;
}

async function readActualFiles(rootDirectory) {
  const entries = await collectFiles(rootDirectory);
  return Promise.all(
    entries.map(async (filePath) => {
      const bytes = await readFile(filePath);
      const metadata = await stat(filePath);
      const relativePath = relative(rootDirectory, filePath).replaceAll(
        "\\",
        "/",
      );
      return {
        relativePath,
        documentType: documentType(relativePath),
        sizeBytes: metadata.size,
        checksum: `sha256:${createHash("sha256")
          .update(bytes)
          .digest("hex")}`,
      };
    }),
  );
}

async function collectFiles(directory) {
  const entries = await readdir(directory, {
    withFileTypes: true,
  });
  const files = [];
  for (const entry of entries) {
    const entryPath = resolve(directory, entry.name);
    if (entry.isDirectory()) {
      files.push(...(await collectFiles(entryPath)));
    } else if (entry.isFile()) {
      files.push(entryPath);
    }
  }
  return files;
}

function documentType(relativePath) {
  switch (extname(relativePath).toLocaleLowerCase("en-US")) {
    case ".sldasm":
      return "ASSEMBLY";
    case ".sldprt":
      return "PART";
    case ".xlsx":
      return "MODEL_MATRIX";
    default:
      return "OTHER";
  }
}
