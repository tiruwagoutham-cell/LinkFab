import assert from "node:assert/strict";
import { readdir, readFile } from "node:fs/promises";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";

import Ajv2020 from "ajv/dist/2020.js";
import addFormats from "ajv-formats";

const repositoryRoot = resolve(dirname(fileURLToPath(import.meta.url)), "../..");
const schemaDirectory = resolve(
  repositoryRoot,
  "contracts/json-schema/v1",
);
const exampleDirectory = resolve(repositoryRoot, "contracts/examples/v1");

const schemaNames = [
  "common",
  "product-revision",
  "model-template",
  "parameter-definition",
  "rule-revision",
  "cad-binding-revision",
  "generation-job",
  "artifact",
  "worker-receipt",
];

const validCases = [
  ["product-revision", "product-revision.part.valid.json"],
  ["model-template", "model-template.part.valid.json"],
  ["model-template", "model-template.assembly.valid.json"],
  ["parameter-definition", "parameter-definition.diameter.valid.json"],
  ["rule-revision", "rule-revision.part.valid.json"],
  ["cad-binding-revision", "cad-binding-revision.part.valid.json"],
  ["cad-binding-revision", "cad-binding-revision.assembly.valid.json"],
  ["generation-job", "generation-job.part.valid.json"],
  ["generation-job", "generation-job.assembly.valid.json"],
  ["artifact", "artifact.step.valid.json"],
  ["worker-receipt", "worker-receipt.part.valid.json"],
  ["worker-receipt", "worker-receipt.assembly.valid.json"],
];

const invalidCases = [
  ["generation-job", "generation-job.raw-com.invalid.json"],
  ["model-template", "model-template.absolute-path.invalid.json"],
  ["cad-binding-revision", "cad-binding-revision.missing-shared-source.invalid.json"],
];

const schemas = await Promise.all(
  schemaNames.map(async (name) => {
    const content = await readFile(
      resolve(schemaDirectory, `${name}.schema.json`),
      "utf8",
    );
    return JSON.parse(content);
  }),
);
const ajv = new Ajv2020({
  allErrors: true,
  strict: true,
});
addFormats(ajv);
schemas.forEach((schema) => ajv.addSchema(schema));

test("all versioned schemas compile under JSON Schema 2020-12", () => {
  for (const schema of schemas) {
    assert.ok(schema.$id);
    assert.equal(
      schema.$schema,
      "https://json-schema.org/draft/2020-12/schema",
    );
    assert.equal(typeof ajv.getSchema(schema.$id), "function");
  }
});

test("part and assembly examples pass the same versioned contracts", async () => {
  for (const [schemaName, exampleName] of validCases) {
    const example = await readExample(exampleName);
    const validate = ajv.getSchema(schemaId(schemaName));

    assert.ok(validate, `Missing validator for ${schemaName}`);
    assert.equal(
      validate(example),
      true,
      `${exampleName} failed:\n${ajv.errorsText(validate.errors, {
        separator: "\n",
      })}`,
    );
  }
});

test("unsafe or ambiguous CAD inputs are rejected", async () => {
  for (const [schemaName, exampleName] of invalidCases) {
    const example = await readExample(exampleName);
    const validate = ajv.getSchema(schemaId(schemaName));

    assert.ok(validate, `Missing validator for ${schemaName}`);
    assert.equal(
      validate(example),
      false,
      `${exampleName} unexpectedly passed`,
    );
  }
});

test("generation commands expose only the approved business allowlist", () => {
  const commonSchema = schemas.find((schema) =>
    schema.$id.endsWith("/common.schema.json"),
  );
  const commandTypes =
    commonSchema.$defs.AllowlistedCommand.properties.type.enum;

  assert.deepEqual(commandTypes, [
    "SET_EQUATION",
    "SET_COMPONENT_EQUATION",
    "SET_ACTIVE_CONFIGURATION",
    "SET_CUSTOM_PROPERTY",
    "SET_COMPONENT_CUSTOM_PROPERTY",
    "REBUILD",
    "SAVE_AS",
    "EXPORT_BOM",
    "EXPORT_PREVIEW",
    "EXPORT_STEP",
  ]);
  assert.doesNotMatch(JSON.stringify(commonSchema), /ProgID|COM_METHOD|SCRIPT/);
});

test("the example directory contains no undeclared JSON fixtures", async () => {
  const actualFiles = (await readdir(exampleDirectory))
    .filter((name) => name.endsWith(".json"))
    .sort();
  const declaredFiles = [
    ...validCases.map(([, name]) => name),
    ...invalidCases.map(([, name]) => name),
  ].sort();

  assert.deepEqual(actualFiles, declaredFiles);
});

async function readExample(name) {
  return JSON.parse(
    await readFile(resolve(exampleDirectory, name), "utf8"),
  );
}

function schemaId(name) {
  return `https://schemas.linkfab.local/v1/${name}.schema.json`;
}
