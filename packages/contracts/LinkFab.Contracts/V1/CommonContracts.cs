using System.Runtime.Serialization;
using System.Text.Json;

namespace LinkFab.Contracts.V1;

public enum DocumentType
{
    [EnumMember(Value = "PART")]
    Part,
    [EnumMember(Value = "ASSEMBLY")]
    Assembly,
}

public enum Unit
{
    [EnumMember(Value = "mm")]
    Millimeter,
    [EnumMember(Value = "deg")]
    Degree,
    [EnumMember(Value = "none")]
    None,
    [EnumMember(Value = "count")]
    Count,
    [EnumMember(Value = "text")]
    Text,
}

public enum ParameterSource
{
    [EnumMember(Value = "CUSTOMER_INPUT")]
    CustomerInput,
    [EnumMember(Value = "STANDARD_CONFIGURATION")]
    StandardConfiguration,
    [EnumMember(Value = "RULE_DERIVED")]
    RuleDerived,
    [EnumMember(Value = "SYSTEM")]
    System,
}

public enum SuppressionState
{
    [EnumMember(Value = "RESOLVED")]
    Resolved,
    [EnumMember(Value = "SUPPRESSED")]
    Suppressed,
    [EnumMember(Value = "LIGHTWEIGHT")]
    Lightweight,
    [EnumMember(Value = "MISSING")]
    Missing,
    [EnumMember(Value = "UNKNOWN")]
    Unknown,
}

public enum TargetKind
{
    [EnumMember(Value = "ROOT_DOCUMENT")]
    RootDocument,
    [EnumMember(Value = "SHARED_COMPONENT_MODEL")]
    SharedComponentModel,
    [EnumMember(Value = "ROOT_CONFIGURATION")]
    RootConfiguration,
}

public enum FieldKind
{
    [EnumMember(Value = "EQUATION")]
    Equation,
    [EnumMember(Value = "CUSTOM_PROPERTY")]
    CustomProperty,
}

public enum PropertyScope
{
    [EnumMember(Value = "DOCUMENT")]
    Document,
    [EnumMember(Value = "CONFIGURATION")]
    Configuration,
}

public enum CommandType
{
    [EnumMember(Value = "SET_EQUATION")]
    SetEquation,
    [EnumMember(Value = "SET_COMPONENT_EQUATION")]
    SetComponentEquation,
    [EnumMember(Value = "SET_ACTIVE_CONFIGURATION")]
    SetActiveConfiguration,
    [EnumMember(Value = "SET_CUSTOM_PROPERTY")]
    SetCustomProperty,
    [EnumMember(Value = "SET_COMPONENT_CUSTOM_PROPERTY")]
    SetComponentCustomProperty,
    [EnumMember(Value = "REBUILD")]
    Rebuild,
    [EnumMember(Value = "SAVE_AS")]
    SaveAs,
    [EnumMember(Value = "EXPORT_BOM")]
    ExportBom,
    [EnumMember(Value = "EXPORT_PREVIEW")]
    ExportPreview,
    [EnumMember(Value = "EXPORT_STEP")]
    ExportStep,
}

public enum ArtifactType
{
    [EnumMember(Value = "NATIVE_COPY")]
    NativeCopy,
    [EnumMember(Value = "STEP")]
    Step,
    [EnumMember(Value = "GLB")]
    Glb,
    [EnumMember(Value = "BOM_JSON")]
    BomJson,
    [EnumMember(Value = "THUMBNAIL")]
    Thumbnail,
    [EnumMember(Value = "RECEIPT_JSON")]
    ReceiptJson,
    [EnumMember(Value = "LOG")]
    Log,
}

public enum Visibility
{
    [EnumMember(Value = "PRIVATE")]
    Private,
    [EnumMember(Value = "PUBLIC")]
    Public,
}

public enum JobStage
{
    [EnumMember(Value = "QUEUED")]
    Queued,
    [EnumMember(Value = "HEALTH_CHECK")]
    HealthCheck,
    [EnumMember(Value = "DOWNLOAD")]
    Download,
    [EnumMember(Value = "OPEN")]
    Open,
    [EnumMember(Value = "DISCOVER")]
    Discover,
    [EnumMember(Value = "APPLY")]
    Apply,
    [EnumMember(Value = "REBUILD")]
    Rebuild,
    [EnumMember(Value = "READBACK")]
    Readback,
    [EnumMember(Value = "SAVE")]
    Save,
    [EnumMember(Value = "EXPORT")]
    Export,
    [EnumMember(Value = "CONVERT")]
    Convert,
    [EnumMember(Value = "VALIDATE")]
    Validate,
    [EnumMember(Value = "UPLOAD")]
    Upload,
    [EnumMember(Value = "COMPLETE")]
    Complete,
    [EnumMember(Value = "FAILED")]
    Failed,
}

public sealed record ResolvedParameter(
    string ParameterId,
    JsonElement Value,
    Unit Unit,
    ParameterSource Source);

public sealed record SourceIdentity(
    string SourceRelativePath,
    string ReferencedConfiguration);

public sealed record ModelDependency(
    string RelativePath,
    string Checksum,
    DocumentType DocumentType);

public sealed record ComponentSnapshot(
    string InstancePath,
    string DisplayName,
    DocumentType DocumentType,
    string ReferencedConfiguration,
    SuppressionState SuppressionState,
    bool IsLightweight,
    bool IsVirtual,
    SourceIdentity? SharedSourceIdentity);

public sealed record CommandTarget(
    TargetKind TargetKind,
    FieldKind? FieldKind,
    string? Configuration,
    SourceIdentity? SourceIdentity,
    string? EquationName,
    PropertyScope? Scope,
    string? PropertyName);

public sealed record AllowlistedCommand(
    string CommandId,
    CommandType Type,
    CommandTarget? Target,
    JsonElement? Value,
    Unit? Unit,
    string? OutputFileName);

public sealed record ArtifactRequest(
    ArtifactType Type,
    bool Required);

public sealed record ReceiptWarning(
    string Code,
    JobStage Stage,
    string Message);

public sealed record ReceiptError(
    string Code,
    JobStage Stage,
    string Message,
    bool Retryable,
    string? EvidenceObjectKey);

public enum WriteStatus
{
    [EnumMember(Value = "APPLIED")]
    Applied,
    [EnumMember(Value = "SKIPPED")]
    Skipped,
    [EnumMember(Value = "FAILED")]
    Failed,
}

public sealed record WriteResult(
    string CommandId,
    CommandTarget Target,
    JsonElement RequestedValue,
    JsonElement ReadbackValue,
    Unit Unit,
    WriteStatus Status,
    string? Message);

public enum RebuildStatus
{
    [EnumMember(Value = "PASSED")]
    Passed,
    [EnumMember(Value = "FAILED")]
    Failed,
    [EnumMember(Value = "NOT_RUN")]
    NotRun,
}

public sealed record RebuildResult(
    RebuildStatus Status,
    List<ReceiptWarning> Warnings,
    List<ReceiptError> Errors);

public sealed record ResolvedDocument(
    DocumentType DocumentType,
    string Configuration,
    List<ComponentSnapshot> Components);
