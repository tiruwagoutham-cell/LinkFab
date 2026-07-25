using System.Text.Json;
using System.Text.Json.Serialization;

namespace LinkFab.SwWorker.Runner;

public static class RunnerJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
    }
}

public static class RunnerErrorCodes
{
    public const string InvalidArguments = "RUNNER_INVALID_ARGUMENTS";
    public const string UnsafePath = "RUNNER_UNSAFE_PATH";
    public const string SourceNotFound = "RUNNER_SOURCE_NOT_FOUND";
    public const string WorkDirectoryExists = "RUNNER_WORK_DIRECTORY_EXISTS";
    public const string PackageInvalid = "RUNNER_PACKAGE_INVALID";
    public const string SolidWorksStartupFailed = "SW_STARTUP_FAILED";
    public const string ExistingSessionDetected = "SW_EXISTING_SESSION_DETECTED";
    public const string ShutdownTimeout = "SW_SHUTDOWN_TIMEOUT";
    public const string DocumentOpenFailed = "SW_DOCUMENT_OPEN_FAILED";
    public const string DiscoveryFailed = "SW_DISCOVERY_FAILED";
    public const string BindingInvalid = "SW_BINDING_INVALID";
    public const string EquationWriteFailed = "SW_EQUATION_WRITE_FAILED";
    public const string RebuildFailed = "SW_REBUILD_FAILED";
    public const string ReadbackMismatch = "SW_READBACK_MISMATCH";
    public const string ExportFailed = "SW_EXPORT_FAILED";
    public const string ArtifactInvalid = "SW_ARTIFACT_INVALID";
    public const string AssemblyTraversalFailed = "SW_ASSEMBLY_TRAVERSAL_FAILED";
    public const string AssemblyDependencyUnresolved =
        "SW_ASSEMBLY_DEPENDENCY_UNRESOLVED";
    public const string AssemblyExpectationMismatch =
        "SW_ASSEMBLY_EXPECTATION_MISMATCH";
    public const string Unhandled = "RUNNER_UNHANDLED";
}

public sealed class RunnerFailureException : Exception
{
    public RunnerFailureException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public RunnerFailureException(
        string code,
        string message,
        Exception innerException)
        : base(message, innerException)
    {
        Code = code;
    }

    public string Code { get; }
}

public sealed record RunnerFailure(
    string Schema,
    string Code,
    string Message);

public sealed record PartDiscoveryReceipt(
    string Schema,
    string RunId,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt,
    string SourceChecksum,
    string WorkingCopyChecksum,
    string SolidWorksRevision,
    int DocumentType,
    string ActiveConfiguration,
    IReadOnlyList<DiscoveredConfiguration> Configurations,
    int OpenError,
    int OpenWarning);

public sealed record DiscoveredConfiguration(
    string Name,
    IReadOnlyList<DiscoveredEquation> Equations);

public sealed record WasherBinding(
    string TargetKind,
    string FieldKind,
    string Configuration,
    string EquationName);

public sealed record WasherParameterPlan(
    string ParameterCode,
    string ParameterId,
    WasherBinding Binding,
    decimal RequestedValue,
    decimal ExpectedReadback,
    decimal ReadbackTolerance);

public sealed record WasherSpikePlan(
    string CaseId,
    string ExpectedModelName,
    string SourcePath,
    string SourceChecksum,
    string Configuration,
    IReadOnlyList<WasherParameterPlan> Parameters);

public sealed record SpikeSource(
    string SourceChecksum,
    string WorkingCopyChecksum);

public sealed record SpikeResolvedDocument(
    string DocumentType,
    string Configuration,
    IReadOnlyList<object> Components);

public sealed record SpikeWrite(
    string CommandId,
    string ParameterCode,
    WasherBinding Target,
    decimal RequestedValue,
    decimal ReadbackValue,
    string Unit,
    decimal Tolerance,
    int EquationIndex,
    string BeforeExpression,
    string AppliedExpression,
    string ReadbackExpression,
    string Status);

public sealed record SpikeRebuild(
    string Status,
    string Method,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors);

public sealed record SpikeArtifactValidation(
    string Status);

public sealed record SpikeArtifact(
    string Type,
    string FileName,
    long SizeBytes,
    string Sha256,
    string DataSha256,
    int SaveError,
    int SaveWarning,
    SpikeArtifactValidation Validation);

public sealed record PartSpikeReceipt(
    string Schema,
    string WorkPackage,
    string RunId,
    string CaseId,
    int Attempt,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt,
    string Status,
    string FinalStage,
    string ResolvedModelName,
    SpikeSource Source,
    SpikeResolvedDocument ResolvedDocument,
    IReadOnlyList<SpikeWrite> Writes,
    SpikeRebuild Rebuild,
    IReadOnlyList<SpikeArtifact> Artifacts,
    IReadOnlyList<string> Errors);

public sealed record AssemblyFilePlan(
    string RelativePath,
    string DocumentType,
    long SizeBytes,
    string Checksum);

public sealed record AssemblyDiscoveryPlan(
    string PackageId,
    string PackageRoot,
    string RootAssemblyRelativePath,
    string RootInstancePath,
    string RootConfiguration,
    IReadOnlyList<AssemblyFilePlan> Files,
    IReadOnlyList<AssemblyComponentSnapshot> ExpectedComponents);

public sealed record AssemblyFileVerification(
    string RelativePath,
    long SizeBytes,
    string SourceChecksum,
    string WorkingCopyChecksum);

public sealed record AssemblySharedSourceDiscovery(
    string SourceRelativePath,
    string ReferencedConfiguration,
    IReadOnlyList<string> InstancePaths,
    string EquationDiscoveryStatus,
    IReadOnlyList<DiscoveredEquation> Equations);

public sealed record AssemblyExpectationComparison(
    string Status,
    IReadOnlyList<string> Mismatches);

public sealed record AssemblyDiscoveryReceipt(
    string Schema,
    string WorkPackage,
    string RunId,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt,
    string Status,
    string SolidWorksRevision,
    int DocumentType,
    string RootConfiguration,
    int OpenError,
    int OpenWarning,
    IReadOnlyList<AssemblyFileVerification> Files,
    IReadOnlyList<DiscoveredEquation> RootEquations,
    IReadOnlyList<AssemblyComponentSnapshot> Components,
    IReadOnlyList<AssemblySharedSourceDiscovery> SharedSources,
    AssemblyExpectationComparison Comparison,
    IReadOnlyList<string> Errors);

public sealed record AssemblySpikeCasePlan(
    AssemblyDiscoveryPlan Assembly,
    string CaseId,
    string ArtifactName,
    decimal ReadbackTolerance,
    IReadOnlyDictionary<string, decimal> Inputs,
    IReadOnlyList<AssemblyWriteTarget> WriteTargets);

public sealed record AssemblyEquationWrite(
    string CommandId,
    string ParameterCode,
    string Scope,
    string SourceRelativePath,
    string ReferencedConfiguration,
    string EquationName,
    decimal RequestedValue,
    decimal ReadbackValue,
    string Unit,
    decimal Tolerance,
    int EquationIndex,
    string BeforeExpression,
    string AppliedExpression,
    string ReadbackExpression,
    string Status);

public sealed record AssemblyModelMutation(
    string Scope,
    string SourceRelativePath,
    string ReferencedConfiguration,
    IReadOnlyList<string> InstancePaths,
    IReadOnlyList<string> ParameterCodes,
    int WriteInvocationCount,
    string RebuildStatus,
    string SaveStatus,
    int SaveError,
    int SaveWarning);

public sealed record AssemblySpikeReceipt(
    string Schema,
    string WorkPackage,
    string RunId,
    string CaseId,
    int Attempt,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt,
    string Status,
    string FinalStage,
    string SolidWorksRevision,
    string RootConfiguration,
    string ArtifactName,
    IReadOnlyDictionary<string, decimal> Inputs,
    IReadOnlyList<AssemblyFileVerification> Files,
    AssemblyExpectationComparison Comparison,
    int ComponentCount,
    int SharedSourceCount,
    IReadOnlyList<AssemblyEquationWrite> Writes,
    IReadOnlyList<AssemblyModelMutation> ModelMutations,
    SpikeRebuild Rebuild,
    IReadOnlyList<SpikeArtifact> Artifacts,
    IReadOnlyList<string> Errors);
