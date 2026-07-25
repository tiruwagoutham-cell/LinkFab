import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";

import { validateWasherAcceptancePackage } from "../../scripts/washer-acceptance-core.mjs";

const repositoryRoot = resolve(dirname(fileURLToPath(import.meta.url)), "../..");
const sampleRoot = resolve(repositoryRoot, "samples/part-washer");
const discoveryPath = resolve(sampleRoot, "binding-discovery.json");
const acceptancePath = resolve(sampleRoot, "acceptance-package.json");

test("real COM discovery uniquely binds all washer parameters", async () => {
  const discovery = JSON.parse(await readFile(discoveryPath, "utf8"));
  const acceptancePackage = JSON.parse(
    await readFile(acceptancePath, "utf8"),
  );

  assert.equal(discovery.schema, "linkfab-washer-binding-discovery.v1");
  assert.equal(discovery.workPackage, "LF-P0-005");
  assert.equal(discovery.mode, "READ_ONLY");
  assert.equal(discovery.solidWorksRevision, "33.5.0");
  assert.equal(discovery.documentType, "PART");
  assert.equal(discovery.openError, 0);
  assert.equal(discovery.openWarning, 0);
  assert.equal(discovery.configurations.length, 1);
  assert.equal(discovery.configurations[0].name, "默认");

  const equations = discovery.configurations[0].equations;
  const expectedBindings = new Map([
    ["INNER_DIAMETER", '"内径"'],
    ["OUTER_DIAMETER", '"外径"'],
    ["THICKNESS", '"高度"'],
  ]);

  for (const [parameterCode, target] of expectedBindings) {
    const matches = equations.filter(
      (equation) => equation.target === target && equation.isGlobalVariable,
    );
    assert.equal(
      matches.length,
      1,
      `${parameterCode} must resolve to one global variable.`,
    );

    const parameter = acceptancePackage.parameters.find(
      (candidate) => candidate.parameterCode === parameterCode,
    );
    assert.deepEqual(parameter.binding, {
      targetKind: "ROOT_DOCUMENT",
      fieldKind: "EQUATION",
      configuration: "默认",
      equationName: target,
    });
  }

  assert.equal(
    discovery.sourceChecksum,
    acceptancePackage.source.checksum,
  );
  assert.equal(acceptancePackage.source.configurationStatus, "CONFIRMED");
  assert.equal(acceptancePackage.source.configuration, "默认");

  const validation = validateWasherAcceptancePackage(acceptancePackage, {
    actualSourceChecksum: discovery.sourceChecksum,
  });
  assert.equal(validation.valid, true);
  assert.equal(validation.readyForComSpike, true);
  assert.deepEqual(validation.discoveryRequired, []);
});
