import { spawnSync } from "node:child_process";

const steps = [
  {
    name: "Repository and web tests",
    command: process.execPath,
    arguments: [
      "--test",
      "tests/baseline/repository-baseline.test.mjs",
      "tests/preflight/preflight-core.test.mjs",
      "tests/contract/json-schema-contracts.test.mjs",
      "tests/acceptance/washer-acceptance.test.mjs",
      "tests/acceptance/washer-model-matrix.test.mjs",
      "tests/acceptance/washer-binding-discovery.test.mjs",
      "tests/acceptance/washer-com-spike-evidence.test.mjs",
      "tests/acceptance/assembly-acceptance.test.mjs",
      "tests/acceptance/assembly-com-discovery-evidence.test.mjs",
      "tests/acceptance/assembly-com-spike-plan.test.mjs",
      "tests/acceptance/assembly-com-spike-evidence.test.mjs",
      "apps/web/tests/baseline.test.mjs",
    ],
  },
  {
    name: "JavaScript syntax checks",
    command: process.execPath,
    arguments: [
      "--check",
      "scripts/check-format.mjs",
    ],
  },
  {
    name: "Washer acceptance core syntax check",
    command: process.execPath,
    arguments: [
      "--check",
      "scripts/washer-acceptance-core.mjs",
    ],
  },
  {
    name: "Washer acceptance CLI syntax check",
    command: process.execPath,
    arguments: [
      "--check",
      "scripts/washer-acceptance.mjs",
    ],
  },
  {
    name: "Washer acceptance builder syntax check",
    command: process.execPath,
    arguments: [
      "--check",
      "scripts/build-washer-acceptance.mjs",
    ],
  },
  {
    name: "Washer COM spike orchestrator syntax check",
    command: process.execPath,
    arguments: [
      "--check",
      "scripts/run-washer-com-spike.mjs",
    ],
  },
  {
    name: "Assembly acceptance core syntax check",
    command: process.execPath,
    arguments: [
      "--check",
      "scripts/assembly-acceptance-core.mjs",
    ],
  },
  {
    name: "Assembly acceptance CLI syntax check",
    command: process.execPath,
    arguments: [
      "--check",
      "scripts/assembly-acceptance.mjs",
    ],
  },
  {
    name: "Assembly discovery orchestrator syntax check",
    command: process.execPath,
    arguments: [
      "--check",
      "scripts/run-assembly-discovery.mjs",
    ],
  },
  {
    name: "Assembly COM spike orchestrator syntax check",
    command: process.execPath,
    arguments: [
      "--check",
      "scripts/run-assembly-com-spike.mjs",
    ],
  },
  {
    name: "Repository format checks",
    command: process.execPath,
    arguments: ["scripts/check-format.mjs"],
  },
  {
    name: ".NET offline baseline restore",
    command: "dotnet",
    arguments: [
      "restore",
      "LinkFab.sln",
      "--configfile",
      "NuGet.Config",
      "--nologo",
    ],
  },
  {
    name: ".NET Release build",
    command: "dotnet",
    arguments: [
      "build",
      "LinkFab.sln",
      "--configuration",
      "Release",
      "--nologo",
      "--no-restore",
    ],
  },
  {
    name: ".NET typed contract smoke tests",
    command: "dotnet",
    arguments: [
      "run",
      "--project",
      "tests/dotnet/LinkFab.Contracts.SmokeTests/LinkFab.Contracts.SmokeTests.csproj",
      "--configuration",
      "Release",
      "--no-build",
      "--no-restore",
      "--",
      ".",
    ],
  },
  {
    name: ".NET SolidWorks Runner smoke tests",
    command: "dotnet",
    arguments: [
      "run",
      "--project",
      "tests/dotnet/LinkFab.SwWorker.Runner.SmokeTests/LinkFab.SwWorker.Runner.SmokeTests.csproj",
      "--configuration",
      "Release",
      "--no-build",
      "--no-restore",
    ],
  },
];

for (const step of steps) {
  console.log(`\n==> ${step.name}`);
  const result = spawnSync(step.command, step.arguments, {
    cwd: process.cwd(),
    encoding: "utf8",
    stdio: "inherit",
    windowsHide: true,
  });

  if (result.error) {
    console.error(result.error.message);
    process.exit(1);
  }

  if (result.status !== 0) {
    process.exit(result.status ?? 1);
  }
}

console.log("\nLinkFab baseline verification passed.");
