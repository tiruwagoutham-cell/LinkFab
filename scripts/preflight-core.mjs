export function extractVersion(value) {
  if (typeof value !== "string") {
    return null;
  }

  const match = value.match(/(?<!\d)\d+(?:\.\d+){0,3}(?!\d)/);
  return match?.[0] ?? null;
}

export function parsePeArchitecture(image) {
  if (!Buffer.isBuffer(image) || image.length < 0x40) {
    return "unknown";
  }

  if (image.readUInt16LE(0) !== 0x5a4d) {
    return "unknown";
  }

  const peOffset = image.readUInt32LE(0x3c);
  if (peOffset < 0 || peOffset + 6 > image.length) {
    return "unknown";
  }

  if (image.toString("ascii", peOffset, peOffset + 4) !== "PE\u0000\u0000") {
    return "unknown";
  }

  const machine = image.readUInt16LE(peOffset + 4);
  return (
    {
      0x014c: "x86",
      0x8664: "x64",
      0xaa64: "arm64",
    }[machine] ?? "unknown"
  );
}

export function summarizeChecks(checks) {
  const summary = {
    PASS: 0,
    WARN: 0,
    MANUAL: 0,
    FAIL: 0,
  };

  for (const check of checks) {
    if (Object.hasOwn(summary, check.status)) {
      summary[check.status] += 1;
    }
  }

  return summary;
}

export function classifyOverallReadiness(checks) {
  if (
    checks.some(
      (check) => check.requiredForNextStep && check.status === "FAIL",
    )
  ) {
    return "BLOCKED";
  }

  if (checks.some((check) => ["FAIL", "WARN"].includes(check.status))) {
    return "READY_WITH_GAPS";
  }

  if (checks.some((check) => check.status === "MANUAL")) {
    return "READY_WITH_MANUAL_CHECKS";
  }

  return "READY";
}
