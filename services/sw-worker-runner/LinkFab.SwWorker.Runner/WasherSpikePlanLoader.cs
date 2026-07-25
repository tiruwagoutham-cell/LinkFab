using System.Text.Json;

namespace LinkFab.SwWorker.Runner;

internal static class WasherSpikePlanLoader
{
    public static WasherSpikePlan Load(string packagePath, string caseId)
    {
        var package = JsonSerializer.Deserialize<WasherAcceptancePackageDto>(
            File.ReadAllText(packagePath),
            RunnerJson.Options)
            ?? throw Invalid("Acceptance package deserialized to null.");

        if (!string.Equals(
            package.Schema,
            "linkfab-washer-acceptance.v1",
            StringComparison.Ordinal))
        {
            throw Invalid($"Unexpected acceptance schema: {package.Schema}");
        }
        if (!string.Equals(
                package.Source.ConfigurationStatus,
                "CONFIRMED",
                StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(package.Source.Configuration))
        {
            throw Invalid("SolidWorks configuration is not confirmed.");
        }

        var acceptanceCase = package.StandardModels.SingleOrDefault(
            candidate => string.Equals(
                candidate.CaseId,
                caseId,
                StringComparison.Ordinal))
            ?? throw Invalid($"Unknown washer case ID: {caseId}");
        var packageDirectory = Path.GetDirectoryName(
            Path.GetFullPath(packagePath))
            ?? throw Invalid("Acceptance package has no parent directory.");
        var sourcePath = Path.GetFullPath(
            Path.Combine(
                packageDirectory,
                package.Source.PrivateRelativePath));
        if (!WorkDirectoryPolicy.IsWithinRoot(packageDirectory, sourcePath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.UnsafePath,
                "Acceptance source path escaped the package directory.");
        }

        var requestedValues = acceptanceCase.Input.ToDictionary(
            value => value.ParameterCode,
            value => value.Value,
            StringComparer.Ordinal);
        var expectedValues = acceptanceCase.ExpectedReadback.ToDictionary(
            value => value.ParameterCode,
            value => value.Value,
            StringComparer.Ordinal);
        var plans = new List<WasherParameterPlan>(package.Parameters.Count);
        foreach (var parameter in package.Parameters)
        {
            if (!requestedValues.TryGetValue(
                    parameter.ParameterCode,
                    out var requestedValue) ||
                !expectedValues.TryGetValue(
                    parameter.ParameterCode,
                    out var expectedValue))
            {
                throw Invalid(
                    $"Case {caseId} is missing {parameter.ParameterCode}.");
            }
            if (!string.Equals(
                    parameter.Binding.Configuration,
                    package.Source.Configuration,
                    StringComparison.Ordinal))
            {
                throw Invalid(
                    $"{parameter.ParameterCode} binding configuration mismatch.");
            }

            plans.Add(
                new WasherParameterPlan(
                    parameter.ParameterCode,
                    parameter.ParameterId,
                    new WasherBinding(
                        parameter.Binding.TargetKind,
                        parameter.Binding.FieldKind,
                        parameter.Binding.Configuration,
                        parameter.Binding.EquationName),
                    requestedValue,
                    expectedValue,
                    parameter.ReadbackTolerance));
        }

        if (plans.Count != 3 ||
            plans.Select(plan => plan.ParameterCode).Distinct().Count() != 3 ||
            plans.Select(plan => plan.Binding.EquationName).Distinct().Count() != 3)
        {
            throw Invalid(
                "Washer spike requires three unique parameters and equation targets.");
        }

        return new WasherSpikePlan(
            acceptanceCase.CaseId,
            acceptanceCase.ExpectedModelName,
            sourcePath,
            package.Source.Checksum,
            package.Source.Configuration,
            plans);
    }

    private static RunnerFailureException Invalid(string message)
    {
        return new RunnerFailureException(
            RunnerErrorCodes.PackageInvalid,
            message);
    }
}

internal sealed class WasherAcceptancePackageDto
{
    public string Schema { get; init; } = string.Empty;

    public WasherSourceDto Source { get; init; } = new();

    public List<WasherParameterDto> Parameters { get; init; } = [];

    public List<WasherCaseDto> StandardModels { get; init; } = [];
}

internal sealed class WasherSourceDto
{
    public string PrivateRelativePath { get; init; } = string.Empty;

    public string Checksum { get; init; } = string.Empty;

    public string ConfigurationStatus { get; init; } = string.Empty;

    public string Configuration { get; init; } = string.Empty;
}

internal sealed class WasherParameterDto
{
    public string ParameterCode { get; init; } = string.Empty;

    public string ParameterId { get; init; } = string.Empty;

    public decimal ReadbackTolerance { get; init; }

    public WasherBindingDto Binding { get; init; } = new();
}

internal sealed class WasherBindingDto
{
    public string TargetKind { get; init; } = string.Empty;

    public string FieldKind { get; init; } = string.Empty;

    public string Configuration { get; init; } = string.Empty;

    public string EquationName { get; init; } = string.Empty;
}

internal sealed class WasherCaseDto
{
    public string CaseId { get; init; } = string.Empty;

    public string ExpectedModelName { get; init; } = string.Empty;

    public List<WasherValueDto> Input { get; init; } = [];

    public List<WasherValueDto> ExpectedReadback { get; init; } = [];
}

internal sealed class WasherValueDto
{
    public string ParameterCode { get; init; } = string.Empty;

    public decimal Value { get; init; }
}
