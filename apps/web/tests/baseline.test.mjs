import assert from "node:assert/strict";
import test from "node:test";

import {
  applicationName,
  businessUiImplemented,
  currentPhase,
} from "../src/project-baseline.mjs";

test("web project stays at the P0 no-business baseline", () => {
  assert.equal(applicationName, "LinkFab");
  assert.equal(currentPhase, "P0");
  assert.equal(businessUiImplemented, false);
});
