import assert from "node:assert/strict";
import test from "node:test";

import {
  classifyOverallReadiness,
  extractVersion,
  parsePeArchitecture,
  summarizeChecks,
} from "../../scripts/preflight-core.mjs";

test("extractVersion accepts product version text without inventing a value", () => {
  assert.equal(extractVersion("v26.2.0"), "26.2.0");
  assert.equal(extractVersion("9.0.314 [C:\\Program Files\\dotnet\\sdk]"), "9.0.314");
  assert.equal(extractVersion("SolidWorks Premium 2025 SP2.0"), "2025");
  assert.equal(extractVersion("not installed"), null);
});

test("parsePeArchitecture identifies x64 and x86 executables", () => {
  const x64Image = createPeImage(0x8664);
  const x86Image = createPeImage(0x014c);

  assert.equal(parsePeArchitecture(x64Image), "x64");
  assert.equal(parsePeArchitecture(x86Image), "x86");
  assert.equal(parsePeArchitecture(Buffer.from("not a PE file")), "unknown");
});

test("summarizeChecks counts every readiness state", () => {
  assert.deepEqual(
    summarizeChecks([
      { status: "PASS" },
      { status: "PASS" },
      { status: "WARN" },
      { status: "MANUAL" },
      { status: "FAIL" },
    ]),
    {
      PASS: 2,
      WARN: 1,
      MANUAL: 1,
      FAIL: 1,
    },
  );
});

test("overall readiness distinguishes blockers from known gaps", () => {
  assert.equal(
    classifyOverallReadiness([
      { requiredForNextStep: true, status: "PASS" },
      { requiredForNextStep: false, status: "MANUAL" },
    ]),
    "READY_WITH_MANUAL_CHECKS",
  );
  assert.equal(
    classifyOverallReadiness([
      { requiredForNextStep: true, status: "PASS" },
      { requiredForNextStep: false, status: "WARN" },
    ]),
    "READY_WITH_GAPS",
  );
  assert.equal(
    classifyOverallReadiness([
      { requiredForNextStep: true, status: "FAIL" },
      { requiredForNextStep: false, status: "PASS" },
    ]),
    "BLOCKED",
  );
  assert.equal(
    classifyOverallReadiness([
      { requiredForNextStep: true, status: "PASS" },
      { requiredForNextStep: false, status: "PASS" },
    ]),
    "READY",
  );
});

function createPeImage(machine) {
  const image = Buffer.alloc(256);
  image.writeUInt16LE(0x5a4d, 0);
  image.writeUInt32LE(0x80, 0x3c);
  image.write("PE\0\0", 0x80, "ascii");
  image.writeUInt16LE(machine, 0x84);
  return image;
}
