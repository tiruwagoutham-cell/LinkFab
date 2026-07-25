import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";

const repositoryRoot = resolve(dirname(fileURLToPath(import.meta.url)), "../..");

const readRepositoryFile = (relativePath) =>
  readFile(resolve(repositoryRoot, relativePath), "utf8");

test("repository contains the durable control files", async () => {
  const requiredFiles = [
    "AGENTS.md",
    "README.md",
    ".gitignore",
    ".env.example",
    "Directory.Build.props",
    "NuGet.Config",
    "package.json",
    "docs/PROJECT_CHARTER.md",
    "docs/ARCHITECTURE.md",
    "docs/DECISIONS.md",
    "docs/PROGRESS.md",
    "docs/TEST_PLAN.md",
    "docs/SECURITY.md",
  ];

  await Promise.all(requiredFiles.map(readRepositoryFile));
});

test("root package exposes one verification command", async () => {
  const packageJson = JSON.parse(await readRepositoryFile("package.json"));

  assert.equal(packageJson.private, true);
  assert.deepEqual(packageJson.workspaces, ["apps/web"]);
  assert.equal(packageJson.scripts.verify, "node scripts/verify.mjs");
  assert.match(packageJson.scripts["build:dotnet"], /--configfile NuGet\.Config/);
  assert.match(packageJson.scripts["build:dotnet"], /--no-restore/);
});

test("web baseline has no business UI and has a real check", async () => {
  const packageJson = JSON.parse(
    await readRepositoryFile("apps/web/package.json"),
  );
  const baselineSource = await readRepositoryFile(
    "apps/web/src/project-baseline.mjs",
  );

  assert.equal(packageJson.private, true);
  assert.equal(packageJson.scripts.verify, "node --test tests/*.test.mjs");
  assert.match(baselineSource, /export const applicationName = "LinkFab";/);
  assert.doesNotMatch(baselineSource, /TODO|FIXME/);
});

test("dotnet baseline uses strict shared build settings", async () => {
  const buildProps = await readRepositoryFile("Directory.Build.props");
  const nugetConfig = await readRepositoryFile("NuGet.Config");
  const projectFiles = [
    "services/api/LinkFab.Api/LinkFab.Api.csproj",
    "services/sw-worker-supervisor/LinkFab.SwWorker.Supervisor/LinkFab.SwWorker.Supervisor.csproj",
    "services/sw-worker-runner/LinkFab.SwWorker.Runner/LinkFab.SwWorker.Runner.csproj",
    "packages/domain/LinkFab.Domain/LinkFab.Domain.csproj",
    "packages/rule-engine/LinkFab.RuleEngine/LinkFab.RuleEngine.csproj",
    "packages/contracts/LinkFab.Contracts/LinkFab.Contracts.csproj",
  ];

  assert.match(buildProps, /<TargetFramework>net8\.0<\/TargetFramework>/);
  assert.match(buildProps, /<Nullable>enable<\/Nullable>/);
  assert.match(buildProps, /<TreatWarningsAsErrors>true<\/TreatWarningsAsErrors>/);
  assert.match(nugetConfig, /<clear\s*\/>/);
  await Promise.all(projectFiles.map(readRepositoryFile));
});

test("environment files and generated outputs are ignored safely", async () => {
  const gitignore = await readRepositoryFile(".gitignore");
  const envExample = await readRepositoryFile(".env.example");

  for (const requiredPattern of [
    ".env",
    ".env.*",
    "!.env.example",
    "node_modules/",
    "bin/",
    "obj/",
    "dist/",
    "artifacts/",
    "*.SLDPRT",
    "*.SLDASM",
  ]) {
    assert.match(gitignore, new RegExp(escapeRegExp(requiredPattern)));
  }

  assert.doesNotMatch(
    envExample,
    /^(?:[A-Z0-9_]*(?:PASSWORD|SECRET|TOKEN|ACCESS_KEY)[A-Z0-9_]*)[ \t]*=[ \t]*[^\s#]/im,
  );
});

test("AGENTS.md encodes test-first delivery and the canonical command", async () => {
  const agents = await readRepositoryFile("AGENTS.md");

  assert.match(agents, /npm\.cmd run verify/);
  assert.match(agents, /先写测试/);
  assert.match(agents, /\.env/);
  assert.match(agents, /SolidWorks/);
  assert.match(agents, /docs\/PROGRESS\.md/);
});

test("progress file identifies exactly one current work package", async () => {
  const progress = await readRepositoryFile("docs/PROGRESS.md");
  const currentMatches = progress.match(
    /^Current work package:\s+(LF-P\d+-\d{3})$/gm,
  );
  const nextMatches = progress.match(
    /^Next planned work package:\s+(LF-P\d+-\d{3})$/gm,
  );
  const statusMatches = progress.match(
    /^Status:\s+(?:IN_PROGRESS|VERIFYING|ACCEPTED)$/gm,
  );

  assert.equal(currentMatches?.length, 1);
  assert.equal(nextMatches?.length, 1);
  assert.equal(statusMatches?.length, 1);
  assert.notEqual(currentMatches?.[0], nextMatches?.[0]);
});

function escapeRegExp(value) {
  return value.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
}
