using System.Text.Json;

namespace LinkFab.SwWorker.Runner;

internal static class AssemblyDiscoveryPlanLoader
{
    public static AssemblyDiscoveryPlan Load(
        string packagePath,
        string packageRoot)
    {
        var package = JsonSerializer.Deserialize<AssemblyAcceptancePackageDto>(
            File.ReadAllText(packagePath),
            RunnerJson.Options)
            ?? throw Invalid("Assembly acceptance package deserialized to null.");

        if (!string.Equals(
                package.Schema,
                "linkfab-assembly-acceptance.v1",
                StringComparison.Ordinal) ||
            !string.Equals(
                package.WorkPackage,
                "LF-P0-006",
                StringComparison.Ordinal))
        {
            throw Invalid(
                $"Unexpected assembly acceptance package: {package.Schema}/{package.WorkPackage}.");
        }
        if (!string.Equals(
                package.BusinessApproval.Status,
                "APPROVED",
                StringComparison.Ordinal))
        {
            throw Invalid("Assembly expectation is not business-approved.");
        }

        var normalizedRoot = Path.GetFullPath(packageRoot);
        if (!Directory.Exists(normalizedRoot))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.SourceNotFound,
                $"Assembly package root does not exist: {normalizedRoot}");
        }

        var rootAssemblyRelativePath =
            package.Source.RootAssemblyRelativePath;
        EnsureSafePackagePath(
            normalizedRoot,
            rootAssemblyRelativePath,
            "root assembly");
        if (!string.Equals(
                package.AssemblyExpectation.Root.SourceRelativePath,
                rootAssemblyRelativePath,
                StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid(
                "Assembly expectation root does not match the source root assembly.");
        }

        var files = package.Files
            .Select(
                file =>
                {
                    EnsureSafePackagePath(
                        normalizedRoot,
                        file.RelativePath,
                        "package file");
                    return new AssemblyFilePlan(
                        file.RelativePath,
                        file.DocumentType,
                        file.SizeBytes,
                        file.Checksum);
                })
            .ToArray();
        var filePaths = files
            .Select(file => file.RelativePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!filePaths.Contains(rootAssemblyRelativePath))
        {
            throw Invalid("Root assembly is absent from the package file list.");
        }

        var expectedComponents = package.AssemblyExpectation.Components
            .Select(
                component => new AssemblyComponentSnapshot(
                    component.InstancePath,
                    component.DisplayName,
                    component.DocumentType,
                    component.SharedSourceIdentity.SourceRelativePath,
                    component.ReferencedConfiguration,
                    component.SuppressionState,
                    component.IsLightweight,
                    component.IsVirtual))
            .ToArray();
        if (expectedComponents.Length !=
            package.AssemblyExpectation.ExpectedInstanceCount)
        {
            throw Invalid(
                "Expected component count does not match the component manifest.");
        }
        if (expectedComponents
                .Select(component => component.InstancePath)
                .Distinct(StringComparer.Ordinal)
                .Count() != expectedComponents.Length)
        {
            throw Invalid("Expected component instance paths must be unique.");
        }
        foreach (var component in expectedComponents.Where(
                     component => !component.IsVirtual))
        {
            EnsureSafePackagePath(
                normalizedRoot,
                component.SourceRelativePath,
                "component source");
            if (!filePaths.Contains(component.SourceRelativePath))
            {
                throw Invalid(
                    $"Component source is absent from the package file list: {component.SourceRelativePath}");
            }
        }

        var declaredSharedSources =
            package.AssemblyExpectation.SharedSources
                .ToDictionary(
                    source => SharedSourceKey(
                        source.SourceRelativePath,
                        source.ReferencedConfiguration),
                    source => source.ExpectedInstanceCount,
                    StringComparer.OrdinalIgnoreCase);
        var plannedSharedSources = AssemblySharedSourcePlanner.Group(
            expectedComponents);
        if (declaredSharedSources.Count != plannedSharedSources.Count)
        {
            throw Invalid(
                "Declared and component-derived shared source counts differ.");
        }
        foreach (var target in plannedSharedSources)
        {
            var key = SharedSourceKey(
                target.SourceRelativePath,
                target.ReferencedConfiguration);
            if (!declaredSharedSources.TryGetValue(key, out var expectedCount) ||
                expectedCount != target.InstancePaths.Count)
            {
                throw Invalid(
                    $"Shared source count mismatch: {target.SourceRelativePath}|{target.ReferencedConfiguration}");
            }
        }

        return new AssemblyDiscoveryPlan(
            package.PackageId,
            normalizedRoot,
            rootAssemblyRelativePath,
            package.AssemblyExpectation.Root.InstancePath,
            package.AssemblyExpectation.Root.ReferencedConfiguration,
            files,
            expectedComponents);
    }

    private static void EnsureSafePackagePath(
        string root,
        string relativePath,
        string label)
    {
        if (string.IsNullOrWhiteSpace(relativePath) ||
            Path.IsPathRooted(relativePath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.UnsafePath,
                $"Assembly {label} must be a relative path: {relativePath}");
        }

        var resolvedPath = Path.GetFullPath(
            Path.Combine(root, relativePath));
        if (!WorkDirectoryPolicy.IsWithinRoot(root, resolvedPath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.UnsafePath,
                $"Assembly {label} escaped the package root: {relativePath}");
        }
    }

    private static string SharedSourceKey(
        string sourceRelativePath,
        string configuration)
    {
        return $"{sourceRelativePath.Replace('\\', '/')}|{configuration}";
    }

    private static RunnerFailureException Invalid(string message)
    {
        return new RunnerFailureException(
            RunnerErrorCodes.PackageInvalid,
            message);
    }
}

internal sealed class AssemblyAcceptancePackageDto
{
    public string Schema { get; init; } = string.Empty;

    public string PackageId { get; init; } = string.Empty;

    public string WorkPackage { get; init; } = string.Empty;

    public AssemblyAcceptanceSourceDto Source { get; init; } = new();

    public List<AssemblyAcceptanceFileDto> Files { get; init; } = [];

    public AssemblyExpectationDto AssemblyExpectation { get; init; } = new();

    public AssemblyBusinessApprovalDto BusinessApproval { get; init; } = new();
}

internal sealed class AssemblyAcceptanceSourceDto
{
    public string RootAssemblyRelativePath { get; init; } = string.Empty;
}

internal sealed class AssemblyAcceptanceFileDto
{
    public string RelativePath { get; init; } = string.Empty;

    public string DocumentType { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public string Checksum { get; init; } = string.Empty;
}

internal sealed class AssemblyExpectationDto
{
    public AssemblyRootExpectationDto Root { get; init; } = new();

    public int ExpectedInstanceCount { get; init; }

    public List<AssemblyComponentExpectationDto> Components { get; init; } = [];

    public List<AssemblySharedSourceExpectationDto> SharedSources { get; init; } =
        [];
}

internal sealed class AssemblyRootExpectationDto
{
    public string InstancePath { get; init; } = string.Empty;

    public string SourceRelativePath { get; init; } = string.Empty;

    public string ReferencedConfiguration { get; init; } = string.Empty;
}

internal sealed class AssemblyComponentExpectationDto
{
    public string InstancePath { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string DocumentType { get; init; } = string.Empty;

    public string ReferencedConfiguration { get; init; } = string.Empty;

    public string SuppressionState { get; init; } = string.Empty;

    public bool IsLightweight { get; init; }

    public bool IsVirtual { get; init; }

    public AssemblySharedSourceIdentityDto SharedSourceIdentity { get; init; } =
        new();
}

internal sealed class AssemblySharedSourceIdentityDto
{
    public string SourceRelativePath { get; init; } = string.Empty;

    public string ReferencedConfiguration { get; init; } = string.Empty;
}

internal sealed class AssemblySharedSourceExpectationDto
{
    public string SourceRelativePath { get; init; } = string.Empty;

    public string ReferencedConfiguration { get; init; } = string.Empty;

    public int ExpectedInstanceCount { get; init; }
}

internal sealed class AssemblyBusinessApprovalDto
{
    public string Status { get; init; } = string.Empty;
}
