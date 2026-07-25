using System.Text.Json;
using LinkFab.Contracts.V1;

if (args.Length != 1)
{
    throw new InvalidOperationException(
        "Expected the LinkFab repository root as the only argument.");
}

var repositoryRoot = Path.GetFullPath(args[0]);
var examplesRoot = Path.Combine(
    repositoryRoot,
    "contracts",
    "examples",
    "v1");
var serializerOptions = ContractJson.CreateSerializerOptions();

var cases = new[]
{
    ContractCase.Create<ProductRevision>(
        "product-revision.part.valid.json",
        ContractSchemas.ProductRevision),
    ContractCase.Create<ModelTemplate>(
        "model-template.part.valid.json",
        ContractSchemas.ModelTemplate),
    ContractCase.Create<ModelTemplate>(
        "model-template.assembly.valid.json",
        ContractSchemas.ModelTemplate),
    ContractCase.Create<ParameterDefinition>(
        "parameter-definition.diameter.valid.json",
        ContractSchemas.ParameterDefinition),
    ContractCase.Create<RuleRevision>(
        "rule-revision.part.valid.json",
        ContractSchemas.RuleRevision),
    ContractCase.Create<CadBindingRevision>(
        "cad-binding-revision.part.valid.json",
        ContractSchemas.CadBindingRevision),
    ContractCase.Create<CadBindingRevision>(
        "cad-binding-revision.assembly.valid.json",
        ContractSchemas.CadBindingRevision),
    ContractCase.Create<GenerationJob>(
        "generation-job.part.valid.json",
        ContractSchemas.GenerationJob),
    ContractCase.Create<GenerationJob>(
        "generation-job.assembly.valid.json",
        ContractSchemas.GenerationJob),
    ContractCase.Create<Artifact>(
        "artifact.step.valid.json",
        ContractSchemas.Artifact),
    ContractCase.Create<WorkerReceipt>(
        "worker-receipt.part.valid.json",
        ContractSchemas.WorkerReceipt),
    ContractCase.Create<WorkerReceipt>(
        "worker-receipt.assembly.valid.json",
        ContractSchemas.WorkerReceipt),
};

foreach (var contractCase in cases)
{
    var path = Path.Combine(examplesRoot, contractCase.FileName);
    var json = File.ReadAllText(path);
    var instance = JsonSerializer.Deserialize(
        json,
        contractCase.ContractType,
        serializerOptions)
        ?? throw new InvalidOperationException(
            $"{contractCase.FileName} deserialized to null.");
    var schema = contractCase.ContractType
        .GetProperty(nameof(ProductRevision.Schema))
        ?.GetValue(instance) as string;

    if (!string.Equals(schema, contractCase.ExpectedSchema, StringComparison.Ordinal))
    {
        throw new InvalidOperationException(
            $"{contractCase.FileName} has schema '{schema}'.");
    }

    var roundTripJson = JsonSerializer.Serialize(
        instance,
        contractCase.ContractType,
        serializerOptions);
    _ = JsonSerializer.Deserialize(
        roundTripJson,
        contractCase.ContractType,
        serializerOptions)
        ?? throw new InvalidOperationException(
            $"{contractCase.FileName} failed round-trip deserialization.");
}

var partJob = Read<GenerationJob>(
    "generation-job.part.valid.json",
    examplesRoot,
    serializerOptions);
var assemblyJob = Read<GenerationJob>(
    "generation-job.assembly.valid.json",
    examplesRoot,
    serializerOptions);
var assemblyReceipt = Read<WorkerReceipt>(
    "worker-receipt.assembly.valid.json",
    examplesRoot,
    serializerOptions);

Assert(partJob.Model.DocumentType == DocumentType.Part, "Part job type mismatch.");
Assert(
    assemblyJob.Model.DocumentType == DocumentType.Assembly,
    "Assembly job type mismatch.");
Assert(
    assemblyJob.Commands.Any(
        command => command.Type == CommandType.SetComponentEquation),
    "Assembly job is missing its component equation command.");
Assert(
    assemblyReceipt.ResolvedDocument.Components.Count == 2,
    "Assembly receipt must preserve both repeated component instances.");
Assert(
    assemblyReceipt.ResolvedDocument.Components
        .Select(component => component.SharedSourceIdentity)
        .Distinct()
        .Count() == 1,
    "Repeated assembly instances must share one source identity.");

Console.WriteLine(
    $"Validated {cases.Length} typed contract examples, including part and assembly jobs.");

static T Read<T>(
    string fileName,
    string examplesRoot,
    JsonSerializerOptions serializerOptions)
{
    var json = File.ReadAllText(Path.Combine(examplesRoot, fileName));
    return JsonSerializer.Deserialize<T>(json, serializerOptions)
        ?? throw new InvalidOperationException($"{fileName} deserialized to null.");
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

internal sealed record ContractCase(
    string FileName,
    Type ContractType,
    string ExpectedSchema)
{
    public static ContractCase Create<T>(
        string fileName,
        string expectedSchema)
    {
        return new ContractCase(fileName, typeof(T), expectedSchema);
    }
}
