import assert from "node:assert/strict";
import { readdir, readFile } from "node:fs/promises";
import { extname, join, relative } from "node:path";

const repositoryRoot = process.cwd();
const ignoredDirectories = new Set([
  ".git",
  ".vs",
  "artifacts",
  "bin",
  "dist",
  "logs",
  "node_modules",
  "obj",
  "outputs",
  "work",
]);
const checkedExtensions = new Set([
  ".cs",
  ".csproj",
  ".json",
  ".md",
  ".mjs",
  ".props",
  ".sln",
]);
const explicitlyCheckedFiles = new Set([
  ".editorconfig",
  ".env.example",
  ".gitignore",
]);

const files = await collectFiles(repositoryRoot);
const failures = [];

for (const filePath of files) {
  const relativePath = relative(repositoryRoot, filePath).replaceAll("\\", "/");
  const extension = extname(filePath);

  if (
    !checkedExtensions.has(extension) &&
    !explicitlyCheckedFiles.has(relativePath)
  ) {
    continue;
  }

  const content = await readFile(filePath, "utf8");
  if (content.includes("\u0000")) {
    failures.push(`${relativePath}: contains a NUL byte`);
  }
  if (!content.endsWith("\n")) {
    failures.push(`${relativePath}: missing final newline`);
  }

  const lines = content.split("\n");
  lines.forEach((line, index) => {
    if (/[ \t]+$/.test(line)) {
      failures.push(`${relativePath}:${index + 1}: trailing whitespace`);
    }
  });
}

assert.deepEqual(
  failures,
  [],
  `Formatting check failed:\n${failures.join("\n")}`,
);

console.log(`Formatting check passed for ${files.length} repository files.`);

async function collectFiles(directory) {
  const entries = await readdir(directory, { withFileTypes: true });
  const nestedFiles = [];

  for (const entry of entries) {
    if (entry.isDirectory() && ignoredDirectories.has(entry.name)) {
      continue;
    }

    const entryPath = join(directory, entry.name);
    if (entry.isDirectory()) {
      nestedFiles.push(...(await collectFiles(entryPath)));
    } else if (entry.isFile()) {
      nestedFiles.push(entryPath);
    }
  }

  return nestedFiles;
}
