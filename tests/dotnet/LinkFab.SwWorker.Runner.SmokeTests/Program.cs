using System.Globalization;
using System.Reflection;
using LinkFab.SwWorker.Runner;

Assert(Environment.Is64BitProcess, "Runner smoke tests must execute as x64.");

var mainMethod = typeof(ProgramEntry).GetMethod(
    nameof(ProgramEntry.Main),
    BindingFlags.Public | BindingFlags.Static)
    ?? throw new InvalidOperationException(
        "Runner must expose a public process entry point.");
Assert(
    mainMethod.GetCustomAttribute<STAThreadAttribute>() is not null,
    "Runner entry point must use STAThread.");

var caseIds = Enumerable
    .Range(2, 29)
    .Select(row => $"washer-row-{row:000}")
    .ToArray();
var representativeCases = WasherSpikeSelection.SelectRepresentativeCaseIds(caseIds);
AssertSequence(
    representativeCases,
    ["washer-row-002", "washer-row-016", "washer-row-030"],
    "Representative cases must be the first, middle, and last model.");

var workRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "linkfab-runner-tests"));
var firstAttempt = WorkDirectoryPolicy.GetTaskDirectory(
    workRoot,
    "washer-row-002",
    1);
var secondAttempt = WorkDirectoryPolicy.GetTaskDirectory(
    workRoot,
    "washer-row-002",
    2);
Assert(
    WorkDirectoryPolicy.IsWithinRoot(workRoot, firstAttempt),
    "Task directory escaped the configured work root.");
Assert(
    !string.Equals(firstAttempt, secondAttempt, StringComparison.OrdinalIgnoreCase),
    "Two attempts must use different work directories.");
AssertThrows<ArgumentException>(
    () => WorkDirectoryPolicy.GetTaskDirectory(workRoot, @"..\escape", 1),
    "Path traversal in a case ID must be rejected.");

Assert(
    EquationExpression.WithMillimeterValue(
        @"""外径"" = 0.01m",
        125.5m)
        == @"""外径"" = 125.5mm",
    "Equation RHS replacement must preserve the exact target and use mm.");
Assert(
    EquationExpression.WithMillimeterValue(
        @"""D1@草图1""=5mm",
        decimal.Parse("0.125", CultureInfo.InvariantCulture))
        == @"""D1@草图1"" = 0.125mm",
    "Equation RHS formatting must be invariant and deterministic.");
AssertThrows<FormatException>(
    () => EquationExpression.WithMillimeterValue(@"""外径""", 10m),
    "An expression without '=' must be rejected.");
Assert(
    !ConfigurationActivation.RequiresSwitch("默认", "默认"),
    "The already-active SolidWorks configuration must not be reactivated.");
Assert(
    ConfigurationActivation.RequiresSwitch("默认", "加工"),
    "A different SolidWorks configuration must be activated.");

var discovered = new[]
{
    new DiscoveredEquation(0, @"""内径""", @"""内径"" = 5mm", true, 0.005),
    new DiscoveredEquation(1, @"""外径""", @"""外径"" = 10mm", true, 0.010),
    new DiscoveredEquation(2, @"""高度""", @"""高度"" = 5mm", true, 0.005),
};
var requestedBindings = new Dictionary<string, string>(StringComparer.Ordinal)
{
    ["INNER_DIAMETER"] = @"""内径""",
    ["OUTER_DIAMETER"] = @"""外径""",
    ["THICKNESS"] = @"""高度""",
};
var resolved = EquationBindingValidator.ResolveExactUniqueTargets(
    discovered,
    requestedBindings);
Assert(resolved.Count == 3, "All three washer bindings must resolve.");
Assert(
    resolved["THICKNESS"].Index == 2,
    "THICKNESS resolved to the wrong equation.");

AssertThrows<InvalidOperationException>(
    () => EquationBindingValidator.ResolveExactUniqueTargets(
        discovered,
        new Dictionary<string, string>(requestedBindings, StringComparer.Ordinal)
        {
            ["THICKNESS"] = @"""厚度""",
        }),
    "A missing exact target must be rejected.");
AssertThrows<InvalidOperationException>(
    () => EquationBindingValidator.ResolveExactUniqueTargets(
        [.. discovered, discovered[0] with { Index = 3 }],
        requestedBindings),
    "An ambiguous exact target must be rejected.");
AssertThrows<InvalidOperationException>(
    () => EquationBindingValidator.ResolveExactUniqueTargets(
        discovered,
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["INNER_DIAMETER"] = @"""内径""",
            ["OUTER_DIAMETER"] = @"""外径""",
            ["THICKNESS"] = @"""外径""",
        }),
    "Two parameters must not bind to the same equation.");

Assert(
    ReadbackValidation.IsWithinTolerance(10m, 10.001m, 0.001m),
    "Readback tolerance must be inclusive.");
Assert(
    !ReadbackValidation.IsWithinTolerance(10m, 10.0011m, 0.001m),
    "Readback outside tolerance must fail.");

const string firstStep =
    "ISO-10303-21;\nHEADER;\nFILE_NAME('a','first');\nENDSEC;\nDATA;\n#1=POINT();\nENDSEC;\nEND-ISO-10303-21;";
const string secondStep =
    "ISO-10303-21;\nHEADER;\nFILE_NAME('b','second');\nENDSEC;\nDATA;\n#1=POINT();\nENDSEC;\nEND-ISO-10303-21;";
const string changedStep =
    "ISO-10303-21;\nHEADER;\nFILE_NAME('c','third');\nENDSEC;\nDATA;\n#1=OTHER();\nENDSEC;\nEND-ISO-10303-21;";
const string reorderedFirstStep =
    "ISO-10303-21;\nHEADER;\nENDSEC;\nDATA;\n#1 = LOCAL_TIME ( 1, 2, 3.0, #2 ) ;\n#2 = POINT ( #3 ) ;\n#3 = VALUE ( 5.0 ) ;\nENDSEC;\nEND-ISO-10303-21;";
const string reorderedSecondStep =
    "ISO-10303-21;\nHEADER;\nENDSEC;\nDATA;\n#8 = VALUE ( 5.0 ) ;\n#9 = POINT ( #8 ) ;\n#7 = LOCAL_TIME ( 4, 5, 6.0, #9 ) ;\nENDSEC;\nEND-ISO-10303-21;";
Assert(
    StepArtifactFingerprint.ComputeDataSha256(firstStep) ==
        StepArtifactFingerprint.ComputeDataSha256(secondStep),
    "STEP DATA fingerprints must ignore timestamp-bearing headers.");
Assert(
    StepArtifactFingerprint.ComputeDataSha256(firstStep) !=
        StepArtifactFingerprint.ComputeDataSha256(changedStep),
    "STEP DATA fingerprints must detect geometry data changes.");
Assert(
    StepArtifactFingerprint.ComputeDataSha256(reorderedFirstStep) ==
        StepArtifactFingerprint.ComputeDataSha256(reorderedSecondStep),
    "STEP DATA fingerprints must ignore entity ordering, IDs, and export time.");
AssertThrows<InvalidDataException>(
    () => StepArtifactFingerprint.ComputeDataSha256("not a STEP file"),
    "Malformed STEP content must be rejected.");

var firstSummary = new SpikeAttemptSummary(
    "washer-row-002",
    "W-OD10-ID5-T5",
    new Dictionary<string, decimal>(StringComparer.Ordinal)
    {
        ["INNER_DIAMETER"] = 5m,
        ["OUTER_DIAMETER"] = 10m,
        ["THICKNESS"] = 5m,
    },
    "sha256:data");
var secondSummary = firstSummary with
{
    Readbacks = new Dictionary<string, decimal>(
        firstSummary.Readbacks,
        StringComparer.Ordinal),
};
WasherSpikeConsistency.EnsureEquivalent(firstSummary, secondSummary);
AssertThrows<InvalidOperationException>(
    () => WasherSpikeConsistency.EnsureEquivalent(
        firstSummary,
        secondSummary with
        {
            StepDataSha256 = "sha256:changed",
        }),
    "Two attempts with different STEP DATA must be rejected.");

var expectedAssemblyComponents = new[]
{
    CreateAssemblyComponent("desk-1/leg-1", "leg.SLDPRT", "默认"),
    CreateAssemblyComponent("desk-1/leg-2", "leg.SLDPRT", "默认"),
    CreateAssemblyComponent("desk-1/leg-3", "leg.SLDPRT", "默认"),
    CreateAssemblyComponent("desk-1/leg-4", "leg.SLDPRT", "默认"),
    CreateAssemblyComponent("desk-1/long-1", "long.SLDPRT", "默认"),
    CreateAssemblyComponent("desk-1/long-2", "long.SLDPRT", "默认"),
    CreateAssemblyComponent("desk-1/short-1", "short.SLDPRT", "默认"),
    CreateAssemblyComponent("desk-1/short-2", "short.SLDPRT", "默认"),
    CreateAssemblyComponent("desk-1/short-3", "short.SLDPRT", "默认"),
    CreateAssemblyComponent("desk-1/wood-1", "wood.SLDPRT", "默认"),
};
var assemblyComparison = AssemblyExpectationComparer.Compare(
    expectedAssemblyComponents,
    expectedAssemblyComponents.Select(component => component with { }).ToArray());
Assert(
    assemblyComparison.Count == 0,
    "An identical assembly component tree must match its expectation.");

var driftedAssemblyComponents = expectedAssemblyComponents
    .Select(component => component with { })
    .ToArray();
driftedAssemblyComponents[0] = driftedAssemblyComponents[0] with
{
    ReferencedConfiguration = "加工",
};
driftedAssemblyComponents[1] = driftedAssemblyComponents[1] with
{
    SuppressionState = "LIGHTWEIGHT",
    IsLightweight = true,
};
var assemblyDrift = AssemblyExpectationComparer.Compare(
    expectedAssemblyComponents,
    driftedAssemblyComponents);
Assert(
    assemblyDrift.Any(error => error.StartsWith(
        "COMPONENT_CONFIGURATION_MISMATCH:desk-1/leg-1",
        StringComparison.Ordinal)),
    "Assembly comparison must detect referenced-configuration drift.");
Assert(
    assemblyDrift.Any(error => error.StartsWith(
        "COMPONENT_STATE_MISMATCH:desk-1/leg-2",
        StringComparison.Ordinal)),
    "Assembly comparison must detect suppression or lightweight drift.");

var sharedSourceTargets = AssemblySharedSourcePlanner.Group(
    expectedAssemblyComponents);
Assert(
    sharedSourceTargets.Count == 4,
    "Ten component instances must collapse to four shared source targets.");
var legTarget = sharedSourceTargets.Single(
    target => string.Equals(
        target.SourceRelativePath,
        "leg.SLDPRT",
        StringComparison.OrdinalIgnoreCase));
Assert(
    legTarget.InstancePaths.Count == 4,
    "The leg shared source must preserve all four instance paths.");

var assemblyParameterBindings = new[]
{
    new AssemblyParameterBinding(
        "L",
        "ROOT_ASSEMBLY",
        "desk.SLDASM",
        "默认",
        "\"L\""),
    new AssemblyParameterBinding(
        "W",
        "ROOT_ASSEMBLY",
        "desk.SLDASM",
        "默认",
        "\"W\""),
    new AssemblyParameterBinding(
        "H",
        "ROOT_ASSEMBLY",
        "desk.SLDASM",
        "默认",
        "\"H\""),
    new AssemblyParameterBinding(
        "L",
        "SHARED_SOURCE",
        "wood.SLDPRT",
        "默认",
        "\"L\""),
    new AssemblyParameterBinding(
        "W",
        "SHARED_SOURCE",
        "wood.SLDPRT",
        "默认",
        "\"W\""),
};
var assemblyWriteTargets = AssemblyWritePlanner.Create(
    assemblyParameterBindings,
    expectedAssemblyComponents);
Assert(
    assemblyWriteTargets.Count == 2,
    "Five assembly parameter bindings must collapse to two model write targets.");
var rootWriteTarget = assemblyWriteTargets.Single(
    target => string.Equals(
        target.Scope,
        "ROOT_ASSEMBLY",
        StringComparison.Ordinal));
Assert(
    rootWriteTarget.Bindings.Count == 3,
    "The root assembly must receive L, W, and H once.");
var woodWriteTarget = assemblyWriteTargets.Single(
    target => string.Equals(
        target.SourceRelativePath,
        "wood.SLDPRT",
        StringComparison.OrdinalIgnoreCase));
Assert(
    woodWriteTarget.Bindings.Count == 2 &&
        woodWriteTarget.InstancePaths.SequenceEqual(
            ["desk-1/wood-1"],
            StringComparer.Ordinal),
    "The shared wood source must receive L and W once.");
AssertThrows<InvalidOperationException>(
    () => AssemblyWritePlanner.Create(
        [
            .. assemblyParameterBindings,
            new AssemblyParameterBinding(
                "H",
                "ROOT_ASSEMBLY",
                "desk.SLDASM",
                "默认",
                "\"L\""),
        ],
        expectedAssemblyComponents),
    "Two parameters must not target the same equation.");

var mixedConfigurationTargets = AssemblySharedSourcePlanner.Group(
    [
        CreateAssemblyComponent("desk-1/leg-1", "leg.SLDPRT", "默认"),
        CreateAssemblyComponent("desk-1/leg-2", "leg.SLDPRT", "加工"),
    ]);
Assert(
    mixedConfigurationTargets.Count == 2,
    "The same source file with two configurations must create two write targets.");
Assert(
    AssemblySuppressionState.FromSolidWorksValue(0) ==
        new AssemblySuppressionSnapshot("SUPPRESSED", false),
    "SolidWorks suppression code 0 must remain suppressed.");
Assert(
    AssemblySuppressionState.FromSolidWorksValue(1) ==
        new AssemblySuppressionSnapshot("LIGHTWEIGHT", true),
    "SolidWorks suppression code 1 must remain lightweight.");
Assert(
    AssemblySuppressionState.FromSolidWorksValue(2) ==
        new AssemblySuppressionSnapshot("RESOLVED", false),
    "SolidWorks suppression code 2 must remain resolved.");
AssertThrows<RunnerFailureException>(
    () => AssemblySuppressionState.FromSolidWorksValue(5),
    "An internal component ID mismatch must fail traversal.");

var shutdownChecks = 0;
Assert(
    ShutdownWaitPolicy.WaitUntil(
        () => ++shutdownChecks >= 3,
        maxAttempts: 3,
        () => { }),
    "Asynchronous SolidWorks shutdown must be observed before success.");
Assert(
    !ShutdownWaitPolicy.WaitUntil(
        () => false,
        maxAttempts: 2,
        () => { }),
    "SolidWorks shutdown timeout must remain a failure.");

Console.WriteLine(
    "Validated LF-P0-005/007 Runner process and pure-logic constraints.");

static AssemblyComponentSnapshot CreateAssemblyComponent(
    string instancePath,
    string sourceRelativePath,
    string configuration)
{
    var displayName = instancePath[(instancePath.LastIndexOf('/') + 1)..];
    return new AssemblyComponentSnapshot(
        instancePath,
        displayName,
        "PART",
        sourceRelativePath,
        configuration,
        "RESOLVED",
        false,
        false);
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

static void AssertSequence<T>(
    IReadOnlyList<T> actual,
    IReadOnlyList<T> expected,
    string message)
{
    if (!actual.SequenceEqual(expected))
    {
        throw new InvalidOperationException(
            $"{message} Actual: [{string.Join(", ", actual)}].");
    }
}

static void AssertThrows<TException>(Action action, string message)
    where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }

    throw new InvalidOperationException(message);
}
