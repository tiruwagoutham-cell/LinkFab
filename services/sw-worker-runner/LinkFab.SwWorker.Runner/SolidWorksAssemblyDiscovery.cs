using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace LinkFab.SwWorker.Runner;

internal static class SolidWorksAssemblyDiscovery
{
    public static AssemblyComDiscoveryResult Discover(
        AssemblyDiscoveryPlan plan,
        string workingPackageRoot)
    {
        SolidWorksSession? session = null;
        ConfigurationManager? configurationManager = null;
        Configuration? activeConfiguration = null;
        Component2? rootComponent = null;

        try
        {
            session = SolidWorksSession.Start();
            var assemblyPath = ResolveInsideRoot(
                workingPackageRoot,
                plan.RootAssemblyRelativePath);
            var openResult = session.OpenAssembly(
                assemblyPath,
                readOnly: true);
            if (openResult.OpenError != 0)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.DocumentOpenFailed,
                    $"SolidWorks opened the assembly with Error={openResult.OpenError}, Warning={openResult.OpenWarning}.");
            }
            var document = openResult.Document;
            if (document.GetType() !=
                (int)swDocumentTypes_e.swDocASSEMBLY)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.AssemblyTraversalFailed,
                    "SolidWorks did not open an assembly document.");
            }

            configurationManager = document.ConfigurationManager;
            activeConfiguration = configurationManager.ActiveConfiguration;
            var rootConfiguration = activeConfiguration.Name;
            rootComponent = activeConfiguration.GetRootComponent3(false);
            if (rootComponent is null)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.AssemblyTraversalFailed,
                    "SolidWorks returned no root component for the active configuration.");
            }

            var components = new List<AssemblyComponentSnapshot>();
            var sharedSources = new Dictionary<string, SharedSourceBuilder>(
                StringComparer.OrdinalIgnoreCase);
            var discoveryErrors = new List<string>();
            VisitChildren(
                rootComponent,
                plan.RootInstancePath,
                workingPackageRoot,
                components,
                sharedSources,
                discoveryErrors);

            var orderedComponents = components
                .OrderBy(
                    component => component.InstancePath,
                    StringComparer.Ordinal)
                .ToArray();
            var comparisonErrors = AssemblyExpectationComparer.Compare(
                    plan.ExpectedComponents,
                    orderedComponents)
                .ToList();
            if (!string.Equals(
                    rootConfiguration,
                    plan.RootConfiguration,
                    StringComparison.Ordinal))
            {
                comparisonErrors.Add(
                    $"ROOT_CONFIGURATION_MISMATCH:expected={plan.RootConfiguration}:actual={rootConfiguration}");
            }
            comparisonErrors.AddRange(discoveryErrors);
            comparisonErrors.AddRange(
                sharedSources.Values
                    .Where(builder => !builder.EquationsDiscovered)
                    .Select(
                        builder =>
                            $"SHARED_SOURCE_EQUATIONS_UNAVAILABLE:{builder.SourceRelativePath}|{builder.ReferencedConfiguration}"));
            comparisonErrors.Sort(StringComparer.Ordinal);

            return new AssemblyComDiscoveryResult(
                session.Application.RevisionNumber(),
                document.GetType(),
                rootConfiguration,
                openResult.OpenError,
                openResult.OpenWarning,
                SolidWorksPartDiscovery.ReadEquations(document),
                orderedComponents,
                sharedSources.Values
                    .Select(builder => builder.ToDiscovery())
                    .OrderBy(
                        source => source.SourceRelativePath,
                        StringComparer.OrdinalIgnoreCase)
                    .ThenBy(
                        source => source.ReferencedConfiguration,
                        StringComparer.Ordinal)
                    .ToArray(),
                comparisonErrors);
        }
        catch (RunnerFailureException)
        {
            throw;
        }
        catch (COMException exception)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.AssemblyTraversalFailed,
                $"SolidWorks assembly traversal failed: 0x{exception.HResult:X8} {exception.Message}",
                exception);
        }
        finally
        {
            ComObject.Release(rootComponent);
            ComObject.Release(activeConfiguration);
            ComObject.Release(configurationManager);
            session?.Dispose();
        }
    }

    private static void VisitChildren(
        Component2 parent,
        string parentInstancePath,
        string workingPackageRoot,
        ICollection<AssemblyComponentSnapshot> components,
        IDictionary<string, SharedSourceBuilder> sharedSources,
        ICollection<string> discoveryErrors)
    {
        var childrenValue = parent.GetChildren();
        if (childrenValue is not Array children)
        {
            return;
        }

        foreach (var childValue in children)
        {
            if (childValue is not Component2 child)
            {
                continue;
            }

            try
            {
                VisitComponent(
                    child,
                    parentInstancePath,
                    workingPackageRoot,
                    components,
                    sharedSources,
                    discoveryErrors);
            }
            finally
            {
                ComObject.Release(child);
            }
        }
    }

    private static void VisitComponent(
        Component2 component,
        string parentInstancePath,
        string workingPackageRoot,
        ICollection<AssemblyComponentSnapshot> components,
        IDictionary<string, SharedSourceBuilder> sharedSources,
        ICollection<string> discoveryErrors)
    {
        var displayName = GetDisplayName(component.Name2);
        var instancePath = $"{parentInstancePath}/{displayName}";
        var isVirtual = component.IsVirtual;
        var sourceRelativePath = ResolveComponentSource(
            component,
            instancePath,
            isVirtual,
            workingPackageRoot);
        var configuration = component.ReferencedConfiguration;
        if (string.IsNullOrWhiteSpace(configuration))
        {
            discoveryErrors.Add(
                $"COMPONENT_CONFIGURATION_MISSING:{instancePath}");
            configuration = "MISSING";
        }

        var suppression = AssemblySuppressionState.FromSolidWorksValue(
            component.GetSuppression2());
        var snapshot = new AssemblyComponentSnapshot(
            instancePath,
            displayName,
            DocumentType(sourceRelativePath),
            sourceRelativePath,
            configuration,
            suppression.State,
            suppression.IsLightweight,
            isVirtual);
        components.Add(snapshot);

        var sharedSourceKey = SharedSourceKey(
            sourceRelativePath,
            configuration);
        if (!sharedSources.TryGetValue(
                sharedSourceKey,
                out var sourceBuilder))
        {
            sourceBuilder = new SharedSourceBuilder(
                sourceRelativePath,
                configuration);
            sharedSources.Add(sharedSourceKey, sourceBuilder);
        }
        sourceBuilder.InstancePaths.Add(instancePath);
        if (!sourceBuilder.EquationsDiscovered)
        {
            TryReadSharedSourceEquations(
                component,
                sourceBuilder,
                discoveryErrors);
        }

        VisitChildren(
            component,
            instancePath,
            workingPackageRoot,
            components,
            sharedSources,
            discoveryErrors);
    }

    private static void TryReadSharedSourceEquations(
        Component2 component,
        SharedSourceBuilder sourceBuilder,
        ICollection<string> discoveryErrors)
    {
        ModelDoc2? model = null;
        try
        {
            model = component.GetModelDoc2() as ModelDoc2;
            if (model is null)
            {
                return;
            }

            var originalConfiguration =
                SolidWorksPartDiscovery.ReadActiveConfiguration(model);
            if (ConfigurationActivation.RequiresSwitch(
                    originalConfiguration,
                    sourceBuilder.ReferencedConfiguration) &&
                !model.ShowConfiguration2(
                    sourceBuilder.ReferencedConfiguration))
            {
                discoveryErrors.Add(
                    $"SHARED_SOURCE_CONFIGURATION_UNAVAILABLE:{sourceBuilder.SourceRelativePath}|{sourceBuilder.ReferencedConfiguration}");
                return;
            }

            sourceBuilder.Equations.AddRange(
                SolidWorksPartDiscovery.ReadEquations(model));
            sourceBuilder.EquationsDiscovered = true;

            if (ConfigurationActivation.RequiresSwitch(
                    sourceBuilder.ReferencedConfiguration,
                    originalConfiguration) &&
                !model.ShowConfiguration2(originalConfiguration))
            {
                discoveryErrors.Add(
                    $"SHARED_SOURCE_CONFIGURATION_RESTORE_FAILED:{sourceBuilder.SourceRelativePath}|{originalConfiguration}");
            }
        }
        finally
        {
            ComObject.Release(model);
        }
    }

    private static string ResolveComponentSource(
        Component2 component,
        string instancePath,
        bool isVirtual,
        string workingPackageRoot)
    {
        var sourcePath = component.GetPathName();
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            if (isVirtual)
            {
                return $"virtual/{instancePath.Replace('/', '_')}";
            }

            throw new RunnerFailureException(
                RunnerErrorCodes.AssemblyDependencyUnresolved,
                $"Component has no source path: {instancePath}");
        }

        var resolvedPath = Path.GetFullPath(sourcePath);
        if (!WorkDirectoryPolicy.IsWithinRoot(
                workingPackageRoot,
                resolvedPath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.AssemblyDependencyUnresolved,
                $"Component resolved outside the task package: {instancePath} -> {resolvedPath}");
        }
        if (!File.Exists(resolvedPath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.AssemblyDependencyUnresolved,
                $"Component source is missing: {instancePath} -> {resolvedPath}");
        }

        return Path.GetRelativePath(workingPackageRoot, resolvedPath)
            .Replace('\\', '/');
    }

    private static string ResolveInsideRoot(
        string root,
        string relativePath)
    {
        var resolvedPath = Path.GetFullPath(
            Path.Combine(root, relativePath));
        if (!WorkDirectoryPolicy.IsWithinRoot(root, resolvedPath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.UnsafePath,
                $"Assembly path escaped the task package: {relativePath}");
        }
        return resolvedPath;
    }

    private static string GetDisplayName(string componentName)
    {
        var normalized = componentName.Replace('\\', '/');
        var separatorIndex = normalized.LastIndexOf('/');
        return separatorIndex >= 0
            ? normalized[(separatorIndex + 1)..]
            : normalized;
    }

    private static string DocumentType(string sourceRelativePath)
    {
        return Path.GetExtension(sourceRelativePath)
            .ToUpperInvariant() switch
        {
            ".SLDASM" => "ASSEMBLY",
            ".SLDPRT" => "PART",
            _ => "UNKNOWN",
        };
    }

    private static string SharedSourceKey(
        string sourceRelativePath,
        string configuration)
    {
        return $"{sourceRelativePath.Replace('\\', '/')}|{configuration}";
    }

    private sealed class SharedSourceBuilder
    {
        public SharedSourceBuilder(
            string sourceRelativePath,
            string referencedConfiguration)
        {
            SourceRelativePath = sourceRelativePath;
            ReferencedConfiguration = referencedConfiguration;
        }

        public string SourceRelativePath { get; }

        public string ReferencedConfiguration { get; }

        public List<string> InstancePaths { get; } = [];

        public List<DiscoveredEquation> Equations { get; } = [];

        public bool EquationsDiscovered { get; set; }

        public AssemblySharedSourceDiscovery ToDiscovery()
        {
            return new AssemblySharedSourceDiscovery(
                SourceRelativePath,
                ReferencedConfiguration,
                InstancePaths.Order(StringComparer.Ordinal).ToArray(),
                EquationsDiscovered
                    ? "DISCOVERED"
                    : "MODEL_NOT_LOADED",
                Equations);
        }
    }
}

public static class AssemblySuppressionState
{
    public static AssemblySuppressionSnapshot FromSolidWorksValue(int value)
    {
        return value switch
        {
            0 => new AssemblySuppressionSnapshot("SUPPRESSED", false),
            1 => new AssemblySuppressionSnapshot("LIGHTWEIGHT", true),
            2 or 3 => new AssemblySuppressionSnapshot("RESOLVED", false),
            4 => new AssemblySuppressionSnapshot("LIGHTWEIGHT", true),
            5 => throw new RunnerFailureException(
                RunnerErrorCodes.AssemblyTraversalFailed,
                "SolidWorks reported an internal component ID mismatch."),
            _ => throw new RunnerFailureException(
                RunnerErrorCodes.AssemblyTraversalFailed,
                $"SolidWorks returned unknown suppression state: {value}"),
        };
    }
}

public sealed record AssemblySuppressionSnapshot(
    string State,
    bool IsLightweight);

internal sealed record AssemblyComDiscoveryResult(
    string SolidWorksRevision,
    int DocumentType,
    string RootConfiguration,
    int OpenError,
    int OpenWarning,
    IReadOnlyList<DiscoveredEquation> RootEquations,
    IReadOnlyList<AssemblyComponentSnapshot> Components,
    IReadOnlyList<AssemblySharedSourceDiscovery> SharedSources,
    IReadOnlyList<string> Errors);
