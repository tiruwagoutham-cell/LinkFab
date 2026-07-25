using System.Globalization;
using System.Text.Json;

namespace LinkFab.SwWorker.Runner;

internal static class AssemblySpikePlanLoader
{
    public static AssemblySpikeCasePlan Load(
        AssemblyDiscoveryPlan assembly,
        string planPath,
        string matrixPath,
        string caseId)
    {
        var plan = ReadJson<AssemblySpikePlanDto>(planPath);
        var matrix = ReadJson<AssemblyModelMatrixDto>(matrixPath);

        RequireExact(plan.Schema, "linkfab-assembly-com-spike-plan.v1", "schema");
        RequireExact(plan.WorkPackage, "LF-P0-007", "work package");
        RequireExact(plan.AcceptancePackageId, assembly.PackageId, "package ID");
        RequireExact(matrix.Schema, "linkfab-assembly-model-matrix.v1", "matrix schema");
        RequireExact(matrix.Unit, "mm", "matrix unit");
        if (plan.ReadbackToleranceMm < 0 ||
            plan.ReadbackToleranceMm > 1)
        {
            throw Invalid(
                "Assembly readback tolerance must be between 0 and 1 mm.");
        }

        var selectedCase = matrix.Models.SingleOrDefault(
                model => string.Equals(
                    model.CaseId,
                    caseId,
                    StringComparison.Ordinal))
            ?? throw Invalid($"Unknown assembly case ID: {caseId}");
        var inputs = new Dictionary<string, decimal>(
            selectedCase.Input,
            StringComparer.Ordinal);
        if (inputs.Count == 0 ||
            inputs.Any(input =>
                string.IsNullOrWhiteSpace(input.Key) ||
                input.Value <= 0))
        {
            throw Invalid(
                "Assembly case inputs must have names and positive values.");
        }

        var bindings = plan.Bindings
            .Select(
                binding => new AssemblyParameterBinding(
                    binding.ParameterCode,
                    binding.Scope,
                    binding.SourceRelativePath,
                    binding.ReferencedConfiguration,
                    binding.EquationName))
            .ToArray();
        var boundParameters = bindings
            .Select(binding => binding.ParameterCode)
            .ToHashSet(StringComparer.Ordinal);
        if (!boundParameters.SetEquals(inputs.Keys))
        {
            throw Invalid(
                "Assembly bindings and case parameters must have the same names.");
        }

        foreach (var parameterCode in inputs.Keys)
        {
            var rootBindings = bindings.Count(
                binding =>
                    string.Equals(
                        binding.ParameterCode,
                        parameterCode,
                        StringComparison.Ordinal) &&
                    string.Equals(
                        binding.Scope,
                        "ROOT_ASSEMBLY",
                        StringComparison.Ordinal));
            if (rootBindings != 1)
            {
                throw Invalid(
                    $"Parameter '{parameterCode}' must have one root assembly binding.");
            }
        }

        foreach (var binding in bindings.Where(
                     binding => string.Equals(
                         binding.Scope,
                         "ROOT_ASSEMBLY",
                         StringComparison.Ordinal)))
        {
            if (!string.Equals(
                    NormalizePath(binding.SourceRelativePath),
                    NormalizePath(assembly.RootAssemblyRelativePath),
                    StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(
                    binding.ReferencedConfiguration,
                    assembly.RootConfiguration,
                    StringComparison.Ordinal))
            {
                throw Invalid(
                    $"Root binding does not match the approved root assembly: {binding.ParameterCode}");
            }
        }

        IReadOnlyList<AssemblyWriteTarget> writeTargets;
        try
        {
            writeTargets = AssemblyWritePlanner.Create(
                bindings,
                assembly.ExpectedComponents);
        }
        catch (InvalidOperationException exception)
        {
            throw Invalid(exception.Message, exception);
        }

        var artifactName = RenderArtifactName(
            plan.ArtifactNamePattern,
            inputs);
        try
        {
            WorkDirectoryPolicy.EnsureSafeSegment(artifactName);
        }
        catch (ArgumentException exception)
        {
            throw Invalid(
                "Assembly artifact name is not a safe path segment.",
                exception);
        }

        return new AssemblySpikeCasePlan(
            assembly,
            selectedCase.CaseId,
            artifactName,
            plan.ReadbackToleranceMm,
            inputs,
            writeTargets);
    }

    private static T ReadJson<T>(string path)
    {
        if (!File.Exists(path))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.SourceNotFound,
                $"Assembly spike input does not exist: {path}");
        }

        try
        {
            return JsonSerializer.Deserialize<T>(
                    File.ReadAllText(path),
                    RunnerJson.Options)
                ?? throw Invalid(
                    $"Assembly spike input deserialized to null: {path}");
        }
        catch (JsonException exception)
        {
            throw Invalid(
                $"Assembly spike input is invalid JSON: {path}",
                exception);
        }
    }

    private static string RenderArtifactName(
        string pattern,
        IReadOnlyDictionary<string, decimal> inputs)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            throw Invalid("Assembly artifact name pattern is required.");
        }

        var result = pattern;
        foreach (var input in inputs)
        {
            result = result.Replace(
                $"{{{input.Key}}}",
                input.Value.ToString(
                    "0.############################",
                    CultureInfo.InvariantCulture),
                StringComparison.Ordinal);
        }
        if (result.Contains('{', StringComparison.Ordinal) ||
            result.Contains('}', StringComparison.Ordinal))
        {
            throw Invalid(
                "Assembly artifact name pattern has unresolved placeholders.");
        }
        return result;
    }

    private static void RequireExact(
        string actual,
        string expected,
        string label)
    {
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
        {
            throw Invalid(
                $"Assembly spike {label} must be '{expected}', not '{actual}'.");
        }
    }

    private static string NormalizePath(string path)
    {
        return path.Replace('\\', '/');
    }

    private static RunnerFailureException Invalid(
        string message,
        Exception? innerException = null)
    {
        return innerException is null
            ? new RunnerFailureException(
                RunnerErrorCodes.PackageInvalid,
                message)
            : new RunnerFailureException(
                RunnerErrorCodes.PackageInvalid,
                message,
                innerException);
    }
}

internal sealed class AssemblySpikePlanDto
{
    public string Schema { get; init; } = string.Empty;

    public string WorkPackage { get; init; } = string.Empty;

    public string AcceptancePackageId { get; init; } = string.Empty;

    public decimal ReadbackToleranceMm { get; init; }

    public string ArtifactNamePattern { get; init; } = string.Empty;

    public List<AssemblySpikeBindingDto> Bindings { get; init; } = [];
}

internal sealed class AssemblySpikeBindingDto
{
    public string ParameterCode { get; init; } = string.Empty;

    public string Scope { get; init; } = string.Empty;

    public string SourceRelativePath { get; init; } = string.Empty;

    public string ReferencedConfiguration { get; init; } = string.Empty;

    public string EquationName { get; init; } = string.Empty;
}

internal sealed class AssemblyModelMatrixDto
{
    public string Schema { get; init; } = string.Empty;

    public string Unit { get; init; } = string.Empty;

    public List<AssemblyModelCaseDto> Models { get; init; } = [];
}

internal sealed class AssemblyModelCaseDto
{
    public string CaseId { get; init; } = string.Empty;

    public Dictionary<string, decimal> Input { get; init; } =
        new(StringComparer.Ordinal);
}
