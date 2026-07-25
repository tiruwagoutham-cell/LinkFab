import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { readFile } from "node:fs/promises";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";

import { validateWasherAcceptancePackage } from "../../scripts/washer-acceptance-core.mjs";

const repositoryRoot = resolve(dirname(fileURLToPath(import.meta.url)), "../..");
const matrixPath = resolve(
  repositoryRoot,
  "samples/part-washer/model-matrix.json",
);
const acceptancePath = resolve(
  repositoryRoot,
  "samples/part-washer/acceptance-package.json",
);
const privateSourcePath = resolve(
  repositoryRoot,
  "samples/part-washer/private/washer.SLDPRT",
);

test("the extracted workbook matrix preserves all 29 unique source rows", async () => {
  const matrix = JSON.parse(await readFile(matrixPath, "utf8"));

  assert.equal(matrix.schema, "linkfab-washer-model-matrix.v1");
  assert.equal(matrix.provenance, "USER_PROVIDED_WORKBOOK");
  assert.equal(matrix.source.sheetName, "Sheet1");
  assert.equal(matrix.source.range, "A2:C30");
  assert.equal(matrix.source.rowCount, 29);
  assert.match(matrix.source.checksum, /^sha256:[a-f0-9]{64}$/);
  assert.equal(matrix.models.length, 29);

  const sourceRows = matrix.models.map((model) => model.sourceRow);
  assert.deepEqual(sourceRows, Array.from({ length: 29 }, (_, index) => index + 2));

  const inputKeys = matrix.models.map((model) =>
    JSON.stringify(model.input),
  );
  assert.equal(new Set(inputKeys).size, 29);
  assert.equal(
    new Set(matrix.models.map((model) => model.proposedModelName)).size,
    29,
  );

  for (const model of matrix.models) {
    assert.ok(model.input.OUTER_DIAMETER > model.input.INNER_DIAMETER);
    assert.ok(model.input.INNER_DIAMETER > 0);
    assert.ok(model.input.THICKNESS > 0);
    assert.deepEqual(model.expectedReadback, model.input);
  }

  assert.deepEqual(matrix.models[0].input, {
    OUTER_DIAMETER: 10,
    INNER_DIAMETER: 5,
    THICKNESS: 5,
  });
  assert.deepEqual(matrix.models.at(-1).input, {
    OUTER_DIAMETER: 150,
    INNER_DIAMETER: 145,
    THICKNESS: 145,
  });
});

test("the confirmed matrix preserves the user's decisions and pending discovery", async () => {
  const matrix = JSON.parse(await readFile(matrixPath, "utf8"));

  assert.equal(matrix.unit.status, "CONFIRMED");
  assert.equal(matrix.naming.status, "CONFIRMED");
  assert.equal(
    matrix.columnMapping.find((column) => column.sourceHeader === "高度")
      .status,
    "CONFIRMED_BY_USER",
  );
  assert.equal(matrix.businessApproval.status, "APPROVED");
  assert.deepEqual(matrix.businessApproval.pendingDiscovery, [
    "SolidWorks 配置名称",
    "方程式或全局变量原始名称",
  ]);
});

test("the approved acceptance package is ready for COM execution", async () => {
  const acceptancePackage = JSON.parse(
    await readFile(acceptancePath, "utf8"),
  );
  const sourceBytes = await readFile(privateSourcePath);
  const actualSourceChecksum = `sha256:${createHash("sha256")
    .update(sourceBytes)
    .digest("hex")}`;
  const result = validateWasherAcceptancePackage(acceptancePackage, {
    actualSourceChecksum,
  });

  assert.equal(result.valid, true);
  assert.equal(result.readyForComSpike, true);
  assert.equal(result.standardModelCount, 29);
  assert.deepEqual(result.errors, []);
  assert.deepEqual(result.blockers, []);
  assert.deepEqual(result.discoveryRequired, []);
  assert.equal(acceptancePackage.source.configurationStatus, "CONFIRMED");
  assert.equal(acceptancePackage.source.configuration, "默认");
  assert.equal(acceptancePackage.businessApproval.status, "APPROVED");
  assert.equal(
    acceptancePackage.standardModels[0].expectedModelName,
    "W-OD10-ID5-T5",
  );
  assert.equal(
    acceptancePackage.standardModels.at(-1).expectedModelName,
    "W-OD150-ID145-T145",
  );
  assert.ok(
    acceptancePackage.parameters.every(
      (parameter) => parameter.readbackTolerance === 0.001,
    ),
  );
});
