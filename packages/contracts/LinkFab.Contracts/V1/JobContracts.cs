using System.Runtime.Serialization;

namespace LinkFab.Contracts.V1;

public enum GenerationJobStatus
{
    [EnumMember(Value = "QUEUED")]
    Queued,
    [EnumMember(Value = "RUNNING")]
    Running,
    [EnumMember(Value = "SUCCEEDED")]
    Succeeded,
    [EnumMember(Value = "FAILED")]
    Failed,
    [EnumMember(Value = "CANCELLED")]
    Cancelled,
}

public sealed record JobModel(
    string ModelTemplateRevisionId,
    DocumentType DocumentType,
    string SourceChecksum,
    string RootConfiguration,
    string ResolvedModelName);

public sealed record GenerationJob(
    string Schema,
    string JobId,
    string TenantId,
    string RequestedByUserId,
    string TaskSnapshotId,
    string ProductRevisionId,
    string RuleRevisionId,
    string CadBindingRevisionId,
    string ParameterFingerprint,
    Visibility Visibility,
    JobModel Model,
    List<ResolvedParameter> ResolvedParameters,
    List<AllowlistedCommand> Commands,
    List<ArtifactRequest> RequestedArtifacts,
    JobStage Stage,
    GenerationJobStatus Status,
    int Attempt,
    DateTimeOffset CreatedAt);

public enum ArtifactValidationStatus
{
    [EnumMember(Value = "VALID")]
    Valid,
    [EnumMember(Value = "INVALID")]
    Invalid,
    [EnumMember(Value = "NOT_RUN")]
    NotRun,
}

public sealed record ArtifactValidation(
    ArtifactValidationStatus Status,
    List<string> Checks,
    List<string> Warnings);

public sealed record Artifact(
    string Schema,
    string ArtifactId,
    string TenantId,
    string JobId,
    ArtifactType Type,
    Visibility Visibility,
    string StorageObjectKey,
    string MediaType,
    long SizeBytes,
    string Checksum,
    ArtifactValidation Validation,
    DateTimeOffset CreatedAt);

public enum WorkerReceiptStatus
{
    [EnumMember(Value = "SUCCEEDED")]
    Succeeded,
    [EnumMember(Value = "PARTIAL")]
    Partial,
    [EnumMember(Value = "FAILED")]
    Failed,
}

public sealed record WorkerEnvironment(
    string WorkerVersion,
    string SolidWorksVersion,
    string? ConverterVersion,
    string RunnerArchitecture);

public sealed record WorkerSourceSnapshot(
    string ModelTemplateRevisionId,
    string SourceChecksum,
    string? DependencyPackageChecksum,
    string ParameterFingerprint);

public sealed record WorkerReceipt(
    string Schema,
    string ReceiptId,
    string JobId,
    string TenantId,
    string ProductRevisionId,
    string TaskSnapshotId,
    WorkerReceiptStatus Status,
    JobStage FinalStage,
    string ResolvedModelName,
    WorkerEnvironment Environment,
    WorkerSourceSnapshot Source,
    ResolvedDocument ResolvedDocument,
    List<WriteResult> Writes,
    RebuildResult Rebuild,
    List<Artifact> Artifacts,
    List<ReceiptWarning> Warnings,
    List<ReceiptError> Errors,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt);
