import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import { fileURLToPath } from "node:url";

import Ajv2020 from "ajv/dist/2020.js";
import addFormats from "ajv-formats";

const moduleDirectory = dirname(fileURLToPath(import.meta.url));
const schemaPath = resolve(
  moduleDirectory,
  "../samples/assembly/acceptance-package.schema.json",
);
const schema = JSON.parse(readFileSync(schemaPath, "utf8"));
const ajv = new Ajv2020({
  allErrors: true,
  strict: true,
});
addFormats(ajv);
const validateSchema = ajv.compile(schema);

export function validateAssemblyAcceptancePackage(
  acceptancePackage,
  options = {},
) {
  const schemaValid = validateSchema(acceptancePackage);
  const errors = schemaValid
    ? []
    : validateSchema.errors.map(
        (error) =>
          `SCHEMA_VALIDATION:${error.instancePath || "/"}:${error.message}`,
      );
  const blockers = [];
  const missingDependencies = [];
  const unexpectedCadFiles = [];

  if (!acceptancePackage || typeof acceptancePackage !== "object") {
    return createResult({
      errors,
      blockers,
      missingDependencies,
      unexpectedCadFiles,
    });
  }

  validateSafePaths(acceptancePackage, errors);
  const expectedFiles = indexFiles(acceptancePackage.files, errors, "PACKAGE");
  validateSourceFiles(acceptancePackage, expectedFiles, errors);
  validateAssemblyExpectation(acceptancePackage, expectedFiles, errors);

  if (options.actualFiles === undefined) {
    blockers.push("PACKAGE_FILES_NOT_VERIFIED");
  } else {
    validateActualFiles(
      acceptancePackage,
      expectedFiles,
      options.actualFiles,
      errors,
      missingDependencies,
      unexpectedCadFiles,
    );
  }

  if (acceptancePackage.businessApproval?.status !== "APPROVED") {
    blockers.push("BUSINESS_APPROVAL_REQUIRED");
  }

  return createResult({
    acceptancePackage,
    errors,
    blockers,
    missingDependencies,
    unexpectedCadFiles,
  });
}

function validateSafePaths(acceptancePackage, errors) {
  const paths = [
    acceptancePackage.source?.packageRelativePath,
    acceptancePackage.source?.rootAssemblyRelativePath,
    acceptancePackage.source?.modelMatrixRelativePath,
    ...(acceptancePackage.files ?? []).map((file) => file?.relativePath),
    acceptancePackage.assemblyExpectation?.root?.sourceRelativePath,
    ...(acceptancePackage.assemblyExpectation?.sharedSources ?? []).map(
      (source) => source?.sourceRelativePath,
    ),
    ...(acceptancePackage.assemblyExpectation?.components ?? []).map(
      (component) => component?.sharedSourceIdentity?.sourceRelativePath,
    ),
  ];

  for (const candidate of paths) {
    if (typeof candidate === "string" && !isSafeRelativePath(candidate)) {
      errors.push(`UNSAFE_RELATIVE_PATH:${candidate}`);
    }
  }
}

function validateSourceFiles(acceptancePackage, expectedFiles, errors) {
  const rootAssemblyPath =
    acceptancePackage.source?.rootAssemblyRelativePath;
  const rootAssembly = expectedFiles.get(normalizePath(rootAssemblyPath));
  if (!rootAssembly) {
    errors.push(`ROOT_ASSEMBLY_NOT_DECLARED:${rootAssemblyPath ?? "MISSING"}`);
  } else if (rootAssembly.documentType !== "ASSEMBLY") {
    errors.push(`ROOT_ASSEMBLY_DOCUMENT_TYPE:${rootAssemblyPath}`);
  }

  const matrixPath = acceptancePackage.source?.modelMatrixRelativePath;
  const matrix = expectedFiles.get(normalizePath(matrixPath));
  if (!matrix) {
    errors.push(`MODEL_MATRIX_NOT_DECLARED:${matrixPath ?? "MISSING"}`);
  } else if (matrix.documentType !== "MODEL_MATRIX") {
    errors.push(`MODEL_MATRIX_DOCUMENT_TYPE:${matrixPath}`);
  }
}

function validateAssemblyExpectation(
  acceptancePackage,
  expectedFiles,
  errors,
) {
  const expectation = acceptancePackage.assemblyExpectation;
  if (!expectation || typeof expectation !== "object") {
    return;
  }

  const root = expectation.root;
  if (
    root?.sourceRelativePath !==
    acceptancePackage.source?.rootAssemblyRelativePath
  ) {
    errors.push("ROOT_ASSEMBLY_EXPECTATION_MISMATCH");
  }

  const components = Array.isArray(expectation.components)
    ? expectation.components
    : [];
  if (expectation.expectedInstanceCount !== components.length) {
    errors.push(
      `COMPONENT_INSTANCE_COUNT_MISMATCH:expected=${expectation.expectedInstanceCount ?? "MISSING"}:actual=${components.length}`,
    );
  }

  const instancePaths = new Set();
  const observedSharedSourceCounts = new Map();
  const rootPrefix = `${root?.instancePath ?? ""}/`;

  for (const component of components) {
    if (!component || typeof component !== "object") {
      continue;
    }

    if (instancePaths.has(component.instancePath)) {
      errors.push(
        `DUPLICATE_COMPONENT_INSTANCE_PATH:${component.instancePath ?? "MISSING"}`,
      );
    } else {
      instancePaths.add(component.instancePath);
    }

    if (
      typeof component.instancePath === "string" &&
      !component.instancePath.startsWith(rootPrefix)
    ) {
      errors.push(
        `COMPONENT_OUTSIDE_ROOT:${component.instancePath}:${root?.instancePath ?? "MISSING"}`,
      );
    }

    const identity = component.sharedSourceIdentity;
    const identityKey = sharedSourceKey(identity);
    observedSharedSourceCounts.set(
      identityKey,
      (observedSharedSourceCounts.get(identityKey) ?? 0) + 1,
    );

    if (
      identity?.referencedConfiguration !==
      component.referencedConfiguration
    ) {
      errors.push(
        `COMPONENT_CONFIGURATION_IDENTITY_MISMATCH:${component.instancePath ?? "MISSING"}`,
      );
    }

    validateComponentState(component, errors);

    if (!component.isVirtual) {
      const sourceFile = expectedFiles.get(
        normalizePath(identity?.sourceRelativePath),
      );
      if (!sourceFile) {
        errors.push(
          `COMPONENT_SOURCE_NOT_DECLARED:${component.instancePath ?? "MISSING"}:${identity?.sourceRelativePath ?? "MISSING"}`,
        );
      } else if (sourceFile.documentType !== component.documentType) {
        errors.push(
          `COMPONENT_DOCUMENT_TYPE_MISMATCH:${component.instancePath ?? "MISSING"}`,
        );
      }
    }
  }

  const declaredSharedSources = new Map();
  for (const source of expectation.sharedSources ?? []) {
    const identityKey = sharedSourceKey(source);
    if (declaredSharedSources.has(identityKey)) {
      errors.push(`DUPLICATE_SHARED_SOURCE:${identityKey}`);
    } else {
      declaredSharedSources.set(identityKey, source);
    }

    const actualCount = observedSharedSourceCounts.get(identityKey) ?? 0;
    if (source.expectedInstanceCount !== actualCount) {
      errors.push(
        `SHARED_SOURCE_INSTANCE_COUNT_MISMATCH:${formatSharedSourceIdentity(source)}:expected=${source.expectedInstanceCount ?? "MISSING"}:actual=${actualCount}`,
      );
    }
  }

  for (const component of components) {
    const identityKey = sharedSourceKey(component?.sharedSourceIdentity);
    if (!declaredSharedSources.has(identityKey)) {
      errors.push(
        `COMPONENT_SHARED_SOURCE_NOT_DECLARED:${component?.instancePath ?? "MISSING"}:${formatSharedSourceIdentity(component?.sharedSourceIdentity)}`,
      );
    }
  }
}

function validateComponentState(component, errors) {
  const state = component.suppressionState;
  const lightweight = component.isLightweight;
  if (
    (state === "LIGHTWEIGHT" && lightweight !== true) ||
    (state !== "LIGHTWEIGHT" && lightweight === true)
  ) {
    errors.push(
      `COMPONENT_LIGHTWEIGHT_STATE_MISMATCH:${component.instancePath ?? "MISSING"}`,
    );
  }
}

function validateActualFiles(
  acceptancePackage,
  expectedFiles,
  actualFiles,
  errors,
  missingDependencies,
  unexpectedCadFiles,
) {
  const actualFileMap = indexFiles(actualFiles, errors, "ACTUAL");
  const rootPath = normalizePath(
    acceptancePackage.source?.rootAssemblyRelativePath,
  );

  for (const [normalizedPath, expectedFile] of expectedFiles) {
    const actualFile = actualFileMap.get(normalizedPath);
    if (!actualFile) {
      errors.push(`PACKAGE_FILE_MISSING:${expectedFile.relativePath}`);
      if (
        normalizedPath !== rootPath &&
        isCadFile(expectedFile.relativePath)
      ) {
        missingDependencies.push(expectedFile.relativePath);
        errors.push(
          `${acceptancePackage.missingReferencePolicy?.errorCode ?? "ASSEMBLY_DEPENDENCY_MISSING"}:${expectedFile.relativePath}`,
        );
      }
      continue;
    }

    if (actualFile.checksum !== expectedFile.checksum) {
      errors.push(
        `PACKAGE_FILE_CHECKSUM_MISMATCH:${expectedFile.relativePath}`,
      );
    }
    if (actualFile.sizeBytes !== expectedFile.sizeBytes) {
      errors.push(`PACKAGE_FILE_SIZE_MISMATCH:${expectedFile.relativePath}`);
    }
  }

  for (const [normalizedPath, actualFile] of actualFileMap) {
    if (!expectedFiles.has(normalizedPath) && isCadFile(actualFile.relativePath)) {
      unexpectedCadFiles.push(actualFile.relativePath);
      errors.push(`UNEXPECTED_CAD_FILE:${actualFile.relativePath}`);
    }
  }

  missingDependencies.sort(comparePaths);
  unexpectedCadFiles.sort(comparePaths);
}

function indexFiles(files, errors, label) {
  const result = new Map();
  for (const file of Array.isArray(files) ? files : []) {
    if (!file || typeof file !== "object") {
      continue;
    }
    const key = normalizePath(file.relativePath);
    if (result.has(key)) {
      errors.push(`${label}_DUPLICATE_FILE:${file.relativePath ?? "MISSING"}`);
    } else {
      result.set(key, file);
    }
  }
  return result;
}

function sharedSourceKey(identity) {
  return `${normalizePath(identity?.sourceRelativePath)}|${identity?.referencedConfiguration ?? "MISSING"}`;
}

function formatSharedSourceIdentity(identity) {
  return `${identity?.sourceRelativePath ?? "MISSING"}|${identity?.referencedConfiguration ?? "MISSING"}`;
}

function normalizePath(candidate) {
  return typeof candidate === "string"
    ? candidate.replaceAll("\\", "/").toLocaleLowerCase("en-US")
    : "missing";
}

function isSafeRelativePath(candidate) {
  const normalized = candidate.replaceAll("\\", "/");
  return (
    normalized.length > 0 &&
    !normalized.startsWith("/") &&
    !/^[A-Za-z]:/.test(normalized) &&
    !normalized.split("/").includes("..")
  );
}

function isCadFile(candidate) {
  return /\.(?:sldasm|sldprt|slddrw)$/i.test(candidate ?? "");
}

function comparePaths(left, right) {
  return left.localeCompare(right, "en-US");
}

function createResult({
  acceptancePackage,
  errors,
  blockers,
  missingDependencies,
  unexpectedCadFiles,
}) {
  const uniqueErrors = [...new Set(errors)];
  const uniqueBlockers = [...new Set(blockers)];
  const valid = uniqueErrors.length === 0;
  return {
    valid,
    readyForComSpike: valid && uniqueBlockers.length === 0,
    componentInstanceCount:
      acceptancePackage?.assemblyExpectation?.components?.length ?? 0,
    sharedSourceCount:
      acceptancePackage?.assemblyExpectation?.sharedSources?.length ?? 0,
    errors: uniqueErrors,
    blockers: uniqueBlockers,
    missingDependencies,
    unexpectedCadFiles,
  };
}
