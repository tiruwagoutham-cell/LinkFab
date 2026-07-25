import { spawnSync } from "node:child_process";
import { constants } from "node:fs";
import { access, readFile, readdir } from "node:fs/promises";
import os from "node:os";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

import {
  classifyOverallReadiness,
  extractVersion,
  parsePeArchitecture,
  summarizeChecks,
} from "./preflight-core.mjs";

const repositoryRoot = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const checks = [];

checks.push(collectNodeCheck());
checks.push(collectNpmCheck());
checks.push(await collectDotnetCheck());
checks.push(collectPowerShellCheck());
checks.push(await collectPostgreSqlCheck());

const solidWorks = await collectSolidWorksEvidence();
checks.push(solidWorks.installationCheck);
checks.push(solidWorks.comRegistrationCheck);
checks.push(solidWorks.interopAssembliesCheck);
checks.push(solidWorks.bitnessCheck);
checks.push(createSolidWorksActivationCheck(solidWorks));
checks.push(createWorkerBitnessCheck(solidWorks));

checks.push(await collectConverterCheck());
checks.push(await collectWorkspacePermissionCheck());
checks.push(await collectTempPermissionCheck());
checks.push(collectInteractiveSessionCheck());
checks.push(createWorkerIdentityCheck());

const report = {
  schemaVersion: 1,
  generatedAt: new Date().toISOString(),
  scope: "LF-P0-002 local machine dependency preflight",
  machine: {
    platform: os.platform(),
    operatingSystem: os.version(),
    release: os.release(),
    architecture: os.arch(),
    hostname: os.hostname(),
    nodeProcessArchitecture: process.arch,
  },
  summary: summarizeChecks(checks),
  overallReadiness: classifyOverallReadiness(checks),
  checks,
  boundaries: [
    "No software was installed, upgraded, removed, or configured.",
    "SolidWorks COM activation and license checkout were not attempted.",
    "A discovered converter is not considered validated until a real STEP-to-GLB sample passes.",
    "Service-account and unattended-session permissions require a later manual test.",
  ],
};

if (process.argv.includes("--json")) {
  console.log(JSON.stringify(report, null, 2));
} else {
  printHumanSummary(report);
}

function collectNodeCheck() {
  const version = extractVersion(process.version);
  const major = Number(version?.split(".")[0] ?? 0);

  return createCheck({
    id: "node",
    label: "Node.js",
    status: major >= 22 ? "PASS" : "FAIL",
    requiredForNextStep: true,
    automation: "AUTO",
    detectedVersion: version,
    paths: [process.execPath],
    verificationCommands: ["node --version", "where.exe node"],
    evidence: {
      processArchitecture: process.arch,
      requiredBaseline: "Node.js >= 22",
    },
    notes:
      major >= 22
        ? "Node.js satisfies the repository baseline."
        : "Node.js is missing or below the repository baseline.",
  });
}

function collectNpmCheck() {
  const npm = process.env.npm_execpath
    ? runCommand(process.execPath, [process.env.npm_execpath, "--version"])
    : runCommand("cmd.exe", ["/d", "/s", "/c", "npm.cmd --version"]);
  const paths = wherePaths("npm.cmd");

  return createCheck({
    id: "npm",
    label: "npm",
    status: npm.exitCode === 0 ? "PASS" : "FAIL",
    requiredForNextStep: true,
    automation: "AUTO",
    detectedVersion: extractVersion(npm.stdout),
    paths,
    verificationCommands: ["npm.cmd --version", "where.exe npm.cmd"],
    evidence: {
      exitCode: npm.exitCode,
    },
    notes:
      npm.exitCode === 0
        ? "npm is callable through npm.cmd on Windows."
        : "npm.cmd could not be executed.",
  });
}

async function collectDotnetCheck() {
  const executablePaths = wherePaths("dotnet.exe");
  const sdkList = runCommand("dotnet", ["--list-sdks"]);
  const runtimeList = runCommand("dotnet", ["--list-runtimes"]);
  const targetPacks = await findTargetPacks();
  const hasNet8CoreRuntime = /Microsoft\.NETCore\.App 8\./.test(
    runtimeList.stdout,
  );
  const hasNet8AspRuntime = /Microsoft\.AspNetCore\.App 8\./.test(
    runtimeList.stdout,
  );
  const hasNet8TargetPack = targetPacks.some((pack) =>
    pack.version.startsWith("8."),
  );
  const ready =
    sdkList.exitCode === 0 &&
    hasNet8CoreRuntime &&
    hasNet8AspRuntime &&
    hasNet8TargetPack;

  return createCheck({
    id: "dotnet",
    label: ".NET SDK and net8.0 target",
    status: ready ? "PASS" : "FAIL",
    requiredForNextStep: true,
    automation: "AUTO",
    detectedVersion: extractVersion(sdkList.stdout),
    paths: executablePaths,
    verificationCommands: [
      "dotnet --list-sdks",
      "dotnet --list-runtimes",
      "Get-ChildItem 'C:\\Program Files\\dotnet\\packs\\Microsoft.NETCore.App.Ref'",
    ],
    evidence: {
      sdks: nonEmptyLines(sdkList.stdout),
      runtimes: nonEmptyLines(runtimeList.stdout),
      targetPacks,
      net8CoreRuntime: hasNet8CoreRuntime,
      net8AspNetCoreRuntime: hasNet8AspRuntime,
    },
    notes: ready
      ? "The installed SDK can build the repository net8.0 projects and both net8.0 runtimes are present."
      : "A required SDK, net8.0 runtime, ASP.NET Core runtime, or target pack is missing.",
  });
}

function collectPowerShellCheck() {
  const result = runPowerShell(
    "$PSVersionTable.PSVersion.ToString(); $PSVersionTable.PSEdition",
  );
  const lines = nonEmptyLines(result.stdout);

  return createCheck({
    id: "powershell",
    label: "Windows PowerShell",
    status: result.exitCode === 0 ? "PASS" : "FAIL",
    requiredForNextStep: true,
    automation: "AUTO",
    detectedVersion: extractVersion(lines[0] ?? ""),
    paths: wherePaths("powershell.exe"),
    verificationCommands: [
      "powershell.exe -NoProfile -Command \"$PSVersionTable\"",
    ],
    evidence: {
      edition: lines[1] ?? null,
    },
    notes:
      result.exitCode === 0
        ? "PowerShell is available for Windows diagnostics and Worker operations."
        : "PowerShell could not be executed.",
  });
}

async function collectPostgreSqlCheck() {
  const psqlPaths = [
    ...wherePaths("psql.exe"),
    ...(await findFiles([
      "C:\\Program Files\\PostgreSQL",
      "D:\\Program Files\\PostgreSQL",
    ], "psql.exe")),
  ];
  const uniquePsqlPaths = unique(psqlPaths);
  const psqlVersion =
    uniquePsqlPaths.length > 0
      ? runCommand(uniquePsqlPaths[0], ["--version"])
      : { exitCode: 1, stdout: "", stderr: "" };
  const services = runPowerShellJson(
    "Get-Service -Name 'postgresql*' -ErrorAction SilentlyContinue | Select-Object Name,Status,StartType | ConvertTo-Json -Compress",
    [],
  );
  const listeners = runPowerShellJson(
    "Get-NetTCPConnection -LocalPort 5432 -State Listen -ErrorAction SilentlyContinue | Select-Object LocalAddress,LocalPort,OwningProcess | ConvertTo-Json -Compress",
    [],
  );
  const dockerPaths = wherePaths("docker.exe");
  const dockerClientVersion =
    dockerPaths.length > 0
      ? runCommand(dockerPaths[0], ["--version"])
      : { exitCode: 1, stdout: "", stderr: "" };
  const dockerServerVersion =
    dockerPaths.length > 0
      ? runCommand(dockerPaths[0], [
          "version",
          "--format",
          "{{.Server.Version}}",
        ])
      : { exitCode: 1, stdout: "", stderr: "" };
  const postgresDetected =
    uniquePsqlPaths.length > 0 ||
    normalizeArray(services).length > 0 ||
    normalizeArray(listeners).length > 0;

  return createCheck({
    id: "postgresql",
    label: "PostgreSQL development option",
    status: postgresDetected ? "PASS" : "WARN",
    requiredForNextStep: false,
    automation: "AUTO",
    detectedVersion: extractVersion(psqlVersion.stdout),
    paths: uniquePsqlPaths,
    verificationCommands: [
      "where.exe psql",
      "psql --version",
      "Get-Service -Name 'postgresql*'",
      "Get-NetTCPConnection -LocalPort 5432 -State Listen",
      "where.exe docker",
    ],
    evidence: {
      services: normalizeArray(services),
      port5432Listeners: normalizeArray(listeners),
      dockerClientVersion:
        dockerClientVersion.exitCode === 0
          ? extractVersion(dockerClientVersion.stdout)
          : null,
      dockerEngineVersion:
        dockerServerVersion.exitCode === 0
          ? extractVersion(dockerServerVersion.stdout)
          : null,
      dockerEngineAvailable: dockerServerVersion.exitCode === 0,
      dockerPaths,
    },
    notes: postgresDetected
      ? "A local PostgreSQL installation or listener was detected. Connectivity and credentials are intentionally not tested."
      : "No local PostgreSQL instance was detected. This does not block LF-P0-003; choose a local or mainland managed instance before P1 database work.",
  });
}

async function collectSolidWorksEvidence() {
  const setup2025 = runCommand("reg.exe", [
    "query",
    "HKLM\\SOFTWARE\\SolidWorks\\SOLIDWORKS 2025\\Setup",
  ]);
  const clsidQuery = runCommand("reg.exe", [
    "query",
    "HKCR\\SldWorks.Application\\CLSID",
    "/ve",
  ]);
  const clsid = clsidQuery.stdout.match(
    /\{[0-9A-F]{8}-[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{12}\}/i,
  )?.[0];
  const localServerQuery = clsid
    ? runCommand("reg.exe", [
        "query",
        `HKCR\\CLSID\\${clsid}\\LocalServer32`,
        "/ve",
      ])
    : { exitCode: 1, stdout: "", stderr: "" };
  const registeredExecutable = extractExecutablePath(localServerQuery.stdout);
  const candidates = unique([
    registeredExecutable,
    "C:\\Program Files\\SOLIDWORKS Corp\\SOLIDWORKS\\SLDWORKS.exe",
    "C:\\Program Files\\SOLIDWORKS Corp\\SOLIDWORKS 2025\\SLDWORKS.exe",
    "D:\\Program Files\\SOLIDWORKS Corp\\SOLIDWORKS\\SLDWORKS.exe",
    "D:\\Program Files\\SOLIDWORKS Corp\\SOLIDWORKS 2025\\SLDWORKS.exe",
  ]);
  const executablePath = await firstExistingPath(candidates);
  const versionInfo = executablePath
    ? runPowerShellJson(
        `$item = Get-Item -LiteralPath '${escapePowerShellLiteral(executablePath)}'; [pscustomobject]@{ FileVersion = $item.VersionInfo.FileVersion; ProductVersion = $item.VersionInfo.ProductVersion; ProductName = $item.VersionInfo.ProductName } | ConvertTo-Json -Compress`,
        null,
      )
    : null;
  const peArchitecture = executablePath
    ? parsePeArchitecture(await readFile(executablePath))
    : "unknown";
  const interopCandidates = executablePath
    ? [
        join(
          dirname(executablePath),
          "api",
          "redist",
          "SolidWorks.Interop.sldworks.dll",
        ),
        join(
          dirname(executablePath),
          "api",
          "redist",
          "SolidWorks.Interop.swconst.dll",
        ),
      ]
    : [];
  const interopPaths = await existingPaths(interopCandidates);
  const interopVersion =
    interopPaths.length > 0
      ? runPowerShellJson(
          `$item = Get-Item -LiteralPath '${escapePowerShellLiteral(interopPaths[0])}'; [pscustomobject]@{ FileVersion = $item.VersionInfo.FileVersion } | ConvertTo-Json -Compress`,
          null,
        )?.FileVersion ?? null
      : null;
  const interopReady = interopPaths.length === 2;
  const registryConfirms2025 = setup2025.exitCode === 0;
  const installationReady = Boolean(executablePath && registryConfirms2025);
  const comReady = Boolean(
    clsid &&
      registeredExecutable &&
      localServerQuery.exitCode === 0 &&
      executablePath,
  );

  return {
    executablePath,
    clsid,
    versionInfo,
    peArchitecture,
    installationCheck: createCheck({
      id: "solidworks-2025",
      label: "SolidWorks 2025 installation",
      status: installationReady ? "PASS" : "FAIL",
      requiredForNextStep: false,
      automation: "AUTO",
      detectedVersion:
        versionInfo?.ProductVersion ?? versionInfo?.FileVersion ?? null,
      paths: executablePath ? [executablePath] : [],
      verificationCommands: [
        "reg.exe query \"HKLM\\SOFTWARE\\SolidWorks\\SOLIDWORKS 2025\\Setup\"",
        "Get-Item '<SLDWORKS.exe>' | Select-Object -ExpandProperty VersionInfo",
      ],
      evidence: {
        productName: versionInfo?.ProductName ?? null,
        fileVersion: versionInfo?.FileVersion ?? null,
        registry2025KeyPresent: registryConfirms2025,
      },
      notes: installationReady
        ? "The SolidWorks 2025 registry key and executable were found without starting SolidWorks."
        : "The SolidWorks 2025 registry key or executable could not be confirmed.",
    }),
    comRegistrationCheck: createCheck({
      id: "solidworks-com-registration",
      label: "SolidWorks COM registration",
      status: comReady ? "PASS" : "FAIL",
      requiredForNextStep: false,
      automation: "AUTO",
      detectedVersion: null,
      paths: registeredExecutable ? [registeredExecutable] : [],
      verificationCommands: [
        "reg.exe query \"HKCR\\SldWorks.Application\\CLSID\" /ve",
        "reg.exe query \"HKCR\\CLSID\\<CLSID>\\LocalServer32\" /ve",
      ],
      evidence: {
        progId: "SldWorks.Application",
        clsid: clsid ?? null,
        localServerRegistered: localServerQuery.exitCode === 0,
      },
      notes: comReady
        ? "The unversioned SolidWorks ProgID resolves to an installed local COM server."
        : "The SolidWorks ProgID or local COM server registration is incomplete.",
    }),
    interopAssembliesCheck: createCheck({
      id: "solidworks-interop-assemblies",
      label: "SolidWorks 2025 interop assemblies",
      status: interopReady ? "PASS" : "FAIL",
      requiredForNextStep: false,
      automation: "AUTO",
      detectedVersion: interopVersion,
      paths: interopPaths,
      verificationCommands: [
        "Get-Item '<SOLIDWORKS>\\api\\redist\\SolidWorks.Interop.sldworks.dll'",
        "Get-Item '<SOLIDWORKS>\\api\\redist\\SolidWorks.Interop.swconst.dll'",
      ],
      evidence: {
        requiredAssemblies: [
          "SolidWorks.Interop.sldworks.dll",
          "SolidWorks.Interop.swconst.dll",
        ],
        bothPresent: interopReady,
      },
      notes: interopReady
        ? "The core 2025 COM interop and enum assemblies are installed beside SolidWorks."
        : "One or both core SolidWorks interop assemblies are missing.",
    }),
    bitnessCheck: createCheck({
      id: "solidworks-bitness",
      label: "SolidWorks executable bitness",
      status: peArchitecture === "x64" ? "PASS" : "FAIL",
      requiredForNextStep: false,
      automation: "AUTO",
      detectedVersion: peArchitecture,
      paths: executablePath ? [executablePath] : [],
      verificationCommands: ["node scripts/preflight.mjs --json"],
      evidence: {
        peArchitecture,
        operatingSystemArchitecture: os.arch(),
        nodeProcessArchitecture: process.arch,
      },
      notes:
        peArchitecture === "x64"
          ? "SolidWorks is x64; the future COM Runner must also execute as x64."
          : "The executable architecture is missing or not x64.",
    }),
  };
}

function createSolidWorksActivationCheck(solidWorks) {
  return createCheck({
    id: "solidworks-com-activation",
    label: "SolidWorks COM activation and license checkout",
    status: "MANUAL",
    requiredForNextStep: false,
    automation: "MANUAL",
    detectedVersion: null,
    paths: solidWorks.executablePath ? [solidWorks.executablePath] : [],
    verificationCommands: [
      "Deferred to LF-P0-005: launch one supervised STA smoke-test process",
    ],
    evidence: {
      attempted: false,
    },
    notes:
      "Not attempted in LF-P0-002 because activation starts a GUI application and can consume a SolidWorks license.",
  });
}

function createWorkerBitnessCheck(solidWorks) {
  return createCheck({
    id: "worker-runner-bitness",
    label: "Worker Runner x64 process",
    status: "MANUAL",
    requiredForNextStep: false,
    automation: "MANUAL",
    detectedVersion: null,
    paths: [
      join(
        repositoryRoot,
        "services",
        "sw-worker-runner",
        "LinkFab.SwWorker.Runner",
      ),
    ],
    verificationCommands: [
      "Deferred to LF-P0-005: build/run the Worker Runner with win-x64 and assert Environment.Is64BitProcess",
    ],
    evidence: {
      solidWorksArchitecture: solidWorks.peArchitecture,
      currentProjectTarget: "net8.0",
      runtimeIdentifierFrozen: false,
    },
    notes:
      "The repository compiles today, but the Worker runtime identifier is intentionally not frozen before the full P0-002 decision report.",
  });
}

async function collectConverterCheck() {
  const commandNames = [
    "gltfpack.exe",
    "assimp.exe",
    "blender.exe",
    "FreeCADCmd.exe",
    "FBX2glTF.exe",
  ];
  const commandPaths = commandNames.flatMap(wherePaths);
  const commonPaths = await existingPaths([
    "C:\\Program Files\\Blender Foundation\\Blender\\blender.exe",
    "C:\\Program Files\\FreeCAD 1.0\\bin\\FreeCADCmd.exe",
    "C:\\Program Files\\FreeCAD 0.21\\bin\\FreeCADCmd.exe",
    "D:\\Program Files\\Blender Foundation\\Blender\\blender.exe",
    "D:\\Program Files\\FreeCAD 1.0\\bin\\FreeCADCmd.exe",
  ]);
  const paths = unique([...commandPaths, ...commonPaths]);

  return createCheck({
    id: "step-glb-converter",
    label: "STEP-to-GLB converter capability",
    status: paths.length > 0 ? "MANUAL" : "WARN",
    requiredForNextStep: false,
    automation: paths.length > 0 ? "MANUAL" : "AUTO",
    detectedVersion: null,
    paths,
    verificationCommands: [
      "Get-Command gltfpack,assimp,blender,FreeCADCmd,FBX2glTF -ErrorAction SilentlyContinue",
      "LF-P0-008 must convert one real part and one real assembly sample",
    ],
    evidence: {
      candidatesDetected: paths.length,
    },
    notes:
      paths.length > 0
        ? "Candidate tools were found, but none is accepted until real STEP-to-GLB conversion and GLB validation pass."
        : "No candidate converter was detected. SolidWorks installation alone does not satisfy the GLB pipeline.",
  });
}

async function collectWorkspacePermissionCheck() {
  const readable = await canAccess(
    repositoryRoot,
    constants.R_OK | constants.W_OK,
  );

  return createCheck({
    id: "workspace-permission",
    label: "Repository read/write permission",
    status: readable ? "PASS" : "FAIL",
    requiredForNextStep: true,
    automation: "AUTO",
    detectedVersion: null,
    paths: [repositoryRoot],
    verificationCommands: [
      "node -e \"require('node:fs').accessSync(process.cwd(), 6)\"",
    ],
    evidence: {
      readWriteAccess: readable,
    },
    notes: readable
      ? "The current process can read and write the LinkFab workspace."
      : "The current process cannot read and write the LinkFab workspace.",
  });
}

async function collectTempPermissionCheck() {
  const tempDirectory = os.tmpdir();
  const readable = await canAccess(
    tempDirectory,
    constants.R_OK | constants.W_OK,
  );

  return createCheck({
    id: "temp-permission",
    label: "Temporary directory read/write permission",
    status: readable ? "PASS" : "FAIL",
    requiredForNextStep: true,
    automation: "AUTO",
    detectedVersion: null,
    paths: [tempDirectory],
    verificationCommands: [
      "node -e \"require('node:fs').accessSync(require('node:os').tmpdir(), 6)\"",
    ],
    evidence: {
      readWriteAccess: readable,
    },
    notes: readable
      ? "The current process can use the local temporary directory."
      : "The current process cannot use the local temporary directory.",
  });
}

function collectInteractiveSessionCheck() {
  const explorer = runPowerShell(
    "Get-Process explorer -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty SessionId",
  );
  const sessionId = nonEmptyLines(explorer.stdout)[0] ?? null;

  return createCheck({
    id: "interactive-session",
    label: "Interactive Windows session",
    status: sessionId ? "PASS" : "WARN",
    requiredForNextStep: false,
    automation: "AUTO",
    detectedVersion: null,
    paths: [],
    verificationCommands: [
      "Get-Process explorer | Select-Object -First 1 SessionId",
    ],
    evidence: {
      explorerSessionId: sessionId,
      sessionName: process.env.SESSIONNAME ?? null,
    },
    notes: sessionId
      ? "An interactive Explorer session is available for later supervised SolidWorks smoke tests."
      : "No interactive Explorer session was detected.",
  });
}

function createWorkerIdentityCheck() {
  return createCheck({
    id: "worker-service-identity",
    label: "Unattended Worker identity and desktop permissions",
    status: "MANUAL",
    requiredForNextStep: false,
    automation: "MANUAL",
    detectedVersion: null,
    paths: [],
    verificationCommands: [
      "Deferred until a dedicated Worker account and SolidWorks license policy are selected",
    ],
    evidence: {
      dedicatedIdentityConfigured: false,
    },
    notes:
      "Current interactive-user success will not prove that a Windows service or scheduled task can start SolidWorks.",
  });
}

function createCheck(check) {
  return {
    id: check.id,
    label: check.label,
    status: check.status,
    requiredForNextStep: check.requiredForNextStep,
    automation: check.automation,
    detectedVersion: check.detectedVersion,
    paths: check.paths,
    verificationCommands: check.verificationCommands,
    evidence: check.evidence,
    notes: check.notes,
  };
}

function runCommand(command, argumentsList) {
  const result = spawnSync(command, argumentsList, {
    cwd: repositoryRoot,
    encoding: "utf8",
    windowsHide: true,
  });

  return {
    exitCode: result.status ?? (result.error ? 1 : 0),
    stdout: result.stdout ?? "",
    stderr: result.stderr ?? result.error?.message ?? "",
  };
}

function runPowerShell(script) {
  return runCommand(
    "C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\powershell.exe",
    [
      "-NoLogo",
      "-NoProfile",
      "-NonInteractive",
      "-ExecutionPolicy",
      "Bypass",
      "-Command",
      script,
    ],
  );
}

function runPowerShellJson(script, fallback) {
  const result = runPowerShell(script);
  if (result.exitCode !== 0 || !result.stdout.trim()) {
    return fallback;
  }

  try {
    return JSON.parse(result.stdout.trim());
  } catch {
    return fallback;
  }
}

function wherePaths(command) {
  const result = runCommand("where.exe", [command]);
  return result.exitCode === 0 ? nonEmptyLines(result.stdout) : [];
}

async function findTargetPacks() {
  const packRoot = "C:\\Program Files\\dotnet\\packs";
  const packNames = [
    "Microsoft.NETCore.App.Ref",
    "Microsoft.AspNetCore.App.Ref",
  ];
  const packs = [];

  for (const packName of packNames) {
    const versions = await safeReadDirectory(join(packRoot, packName));
    versions.forEach((version) => packs.push({ name: packName, version }));
  }

  return packs;
}

async function findFiles(roots, fileName) {
  const script = [
    `$roots = @(${roots.map((root) => `'${escapePowerShellLiteral(root)}'`).join(",")})`,
    "$results = foreach ($root in $roots) {",
    "  if (Test-Path -LiteralPath $root) {",
    `    Get-ChildItem -LiteralPath $root -Filter '${escapePowerShellLiteral(fileName)}' -File -Recurse -ErrorAction SilentlyContinue | Select-Object -ExpandProperty FullName`,
    "  }",
    "}",
    "$results | ConvertTo-Json -Compress",
  ].join("\n");
  return normalizeArray(runPowerShellJson(script, []));
}

async function firstExistingPath(paths) {
  for (const path of paths) {
    if (path && (await canAccess(path, constants.R_OK))) {
      return path;
    }
  }

  return null;
}

async function existingPaths(paths) {
  const found = [];
  for (const path of paths) {
    if (await canAccess(path, constants.R_OK)) {
      found.push(path);
    }
  }
  return found;
}

async function canAccess(path, mode) {
  try {
    await access(path, mode);
    return true;
  } catch {
    return false;
  }
}

async function safeReadDirectory(path) {
  try {
    return await readdir(path);
  } catch {
    return [];
  }
}

function extractExecutablePath(registryOutput) {
  const quoted = registryOutput.match(/"([^"]*SLDWORKS\.exe)"/i)?.[1];
  if (quoted) {
    return quoted;
  }

  return registryOutput.match(/([A-Z]:\\[^\r\n]*?SLDWORKS\.exe)/i)?.[1]?.trim() ??
    null;
}

function escapePowerShellLiteral(value) {
  return value.replaceAll("'", "''");
}

function nonEmptyLines(value) {
  return value
    .split(/\r?\n/)
    .map((line) => line.trim())
    .filter(Boolean);
}

function normalizeArray(value) {
  if (value === null || value === undefined) {
    return [];
  }
  return Array.isArray(value) ? value : [value];
}

function unique(values) {
  return [...new Set(values.filter(Boolean))];
}

function printHumanSummary(report) {
  console.log(`LF-P0-002 readiness: ${report.overallReadiness}`);
  for (const check of report.checks) {
    console.log(
      `${check.status.padEnd(6)} ${check.label}${
        check.detectedVersion ? ` (${check.detectedVersion})` : ""
      }`,
    );
  }
}
