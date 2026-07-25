using System.Runtime.Serialization;

namespace LinkFab.Contracts.V1;

public enum ProductRevisionStatus
{
    [EnumMember(Value = "DRAFT")]
    Draft,
    [EnumMember(Value = "IN_REVIEW")]
    InReview,
    [EnumMember(Value = "PUBLISHED")]
    Published,
    [EnumMember(Value = "RETIRED")]
    Retired,
}

public sealed record ProductRevision(
    string Schema,
    string TenantId,
    string ProductId,
    string ProductRevisionId,
    int RevisionNumber,
    ProductRevisionStatus Status,
    string DisplayName,
    List<string> CategoryPath,
    string ModelTemplateRevisionId,
    string RuleRevisionId,
    string CadBindingRevisionId,
    List<string> ParameterDefinitionIds,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PublishedAt);

public sealed record ModelTemplate(
    string Schema,
    string TenantId,
    string ModelTemplateId,
    string ModelTemplateRevisionId,
    DocumentType DocumentType,
    string OriginalFileName,
    string SourceObjectKey,
    string SourceChecksum,
    int SolidWorksMajorVersion,
    string RootConfiguration,
    List<ModelDependency> Dependencies,
    List<ComponentSnapshot> Components,
    DateTimeOffset CreatedAt);

public enum ParameterDataType
{
    [EnumMember(Value = "NUMBER")]
    Number,
    [EnumMember(Value = "INTEGER")]
    WholeNumber,
    [EnumMember(Value = "BOOLEAN")]
    Logical,
    [EnumMember(Value = "ENUM")]
    Choice,
    [EnumMember(Value = "TEXT")]
    TextValue,
}

public enum ParameterUnitType
{
    [EnumMember(Value = "LENGTH")]
    Length,
    [EnumMember(Value = "ANGLE")]
    Angle,
    [EnumMember(Value = "DIMENSIONLESS")]
    Dimensionless,
    [EnumMember(Value = "COUNT")]
    Count,
    [EnumMember(Value = "TEXT")]
    Text,
}

public sealed record NumericRange(
    decimal Minimum,
    decimal Maximum,
    decimal Step);

public sealed record AllowedValue(
    string Code,
    string Label,
    System.Text.Json.JsonElement Value);

public sealed record ParameterDefinition(
    string Schema,
    string TenantId,
    string ParameterDefinitionId,
    string ProductRevisionId,
    string Code,
    string DisplayName,
    ParameterDataType DataType,
    ParameterUnitType UnitType,
    Unit Unit,
    bool CustomerVisible,
    bool CustomerEditable,
    bool Required,
    int DisplayOrder,
    NumericRange? NumericRange,
    List<AllowedValue>? AllowedValues);

public enum RevisionStatus
{
    [EnumMember(Value = "DRAFT")]
    Draft,
    [EnumMember(Value = "VALIDATED")]
    Validated,
    [EnumMember(Value = "PUBLISHED")]
    Published,
    [EnumMember(Value = "RETIRED")]
    Retired,
}

public enum RuleNodeType
{
    [EnumMember(Value = "PROGRAM")]
    Program,
    [EnumMember(Value = "INPUT")]
    Input,
    [EnumMember(Value = "DERIVE")]
    Derive,
    [EnumMember(Value = "ASSERT")]
    Assert,
    [EnumMember(Value = "LOOKUP")]
    Lookup,
    [EnumMember(Value = "MODEL_NAME")]
    ModelName,
}

public sealed record RuleNode(
    string NodeId,
    RuleNodeType NodeType,
    string? OutputParameterId,
    List<string> Dependencies);

public sealed record RuleAst(
    string AstSchema,
    string RootNodeId,
    List<RuleNode> Nodes);

public sealed record BlockDocument(
    string Format,
    string Checksum);

public enum RuleValidationStatus
{
    [EnumMember(Value = "NOT_RUN")]
    NotRun,
    [EnumMember(Value = "VALID")]
    Valid,
    [EnumMember(Value = "INVALID")]
    Invalid,
}

public sealed record RuleValidation(
    RuleValidationStatus Status,
    List<string> Errors,
    List<string> Warnings);

public sealed record RuleRevision(
    string Schema,
    string TenantId,
    string RuleRevisionId,
    string ProductRevisionId,
    string LanguageVersion,
    RevisionStatus Status,
    RuleAst Ast,
    string SourceText,
    BlockDocument? BlockDocument,
    RuleValidation Validation,
    DateTimeOffset CreatedAt);

public sealed record CadBinding(
    string BindingId,
    string ParameterId,
    CommandType CommandType,
    CommandTarget Target,
    Unit Unit);

public sealed record CadBindingRevision(
    string Schema,
    string TenantId,
    string CadBindingRevisionId,
    string ProductRevisionId,
    string ModelTemplateRevisionId,
    RevisionStatus Status,
    List<CadBinding> Bindings,
    DateTimeOffset CreatedAt);
