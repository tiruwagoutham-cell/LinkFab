namespace LinkFab.SwWorker.Runner;

public sealed record AssemblyComponentSnapshot(
    string InstancePath,
    string DisplayName,
    string DocumentType,
    string SourceRelativePath,
    string ReferencedConfiguration,
    string SuppressionState,
    bool IsLightweight,
    bool IsVirtual);

public sealed record AssemblySharedSourceTarget(
    string SourceRelativePath,
    string ReferencedConfiguration,
    IReadOnlyList<string> InstancePaths);

public sealed record AssemblyParameterBinding(
    string ParameterCode,
    string Scope,
    string SourceRelativePath,
    string ReferencedConfiguration,
    string EquationName);

public sealed record AssemblyWriteTarget(
    string Scope,
    string SourceRelativePath,
    string ReferencedConfiguration,
    IReadOnlyList<string> InstancePaths,
    IReadOnlyList<AssemblyParameterBinding> Bindings);

public static class AssemblyExpectationComparer
{
    public static IReadOnlyList<string> Compare(
        IReadOnlyCollection<AssemblyComponentSnapshot> expected,
        IReadOnlyCollection<AssemblyComponentSnapshot> actual)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);

        var errors = new List<string>();
        var expectedByPath = IndexByInstancePath(expected, "EXPECTED", errors);
        var actualByPath = IndexByInstancePath(actual, "ACTUAL", errors);

        foreach (var expectedComponent in expectedByPath.Values)
        {
            if (!actualByPath.TryGetValue(
                    expectedComponent.InstancePath,
                    out var actualComponent))
            {
                errors.Add(
                    $"COMPONENT_MISSING:{expectedComponent.InstancePath}");
                continue;
            }

            CompareComponent(expectedComponent, actualComponent, errors);
        }

        foreach (var actualComponent in actualByPath.Values)
        {
            if (!expectedByPath.ContainsKey(actualComponent.InstancePath))
            {
                errors.Add(
                    $"COMPONENT_UNEXPECTED:{actualComponent.InstancePath}");
            }
        }

        errors.Sort(StringComparer.Ordinal);
        return errors;
    }

    private static Dictionary<string, AssemblyComponentSnapshot>
        IndexByInstancePath(
            IReadOnlyCollection<AssemblyComponentSnapshot> components,
            string label,
            List<string> errors)
    {
        var indexed = new Dictionary<string, AssemblyComponentSnapshot>(
            StringComparer.Ordinal);
        foreach (var component in components)
        {
            if (!indexed.TryAdd(component.InstancePath, component))
            {
                errors.Add(
                    $"{label}_COMPONENT_INSTANCE_DUPLICATE:{component.InstancePath}");
            }
        }

        return indexed;
    }

    private static void CompareComponent(
        AssemblyComponentSnapshot expected,
        AssemblyComponentSnapshot actual,
        List<string> errors)
    {
        if (!string.Equals(
                expected.DisplayName,
                actual.DisplayName,
                StringComparison.Ordinal) ||
            !string.Equals(
                expected.DocumentType,
                actual.DocumentType,
                StringComparison.Ordinal))
        {
            errors.Add(
                $"COMPONENT_IDENTITY_MISMATCH:{expected.InstancePath}");
        }

        if (!string.Equals(
                NormalizePath(expected.SourceRelativePath),
                NormalizePath(actual.SourceRelativePath),
                StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(
                $"COMPONENT_SOURCE_MISMATCH:{expected.InstancePath}:expected={expected.SourceRelativePath}:actual={actual.SourceRelativePath}");
        }

        if (!string.Equals(
                expected.ReferencedConfiguration,
                actual.ReferencedConfiguration,
                StringComparison.Ordinal))
        {
            errors.Add(
                $"COMPONENT_CONFIGURATION_MISMATCH:{expected.InstancePath}:expected={expected.ReferencedConfiguration}:actual={actual.ReferencedConfiguration}");
        }

        if (!string.Equals(
                expected.SuppressionState,
                actual.SuppressionState,
                StringComparison.Ordinal) ||
            expected.IsLightweight != actual.IsLightweight)
        {
            errors.Add(
                $"COMPONENT_STATE_MISMATCH:{expected.InstancePath}:expected={expected.SuppressionState}/{expected.IsLightweight}:actual={actual.SuppressionState}/{actual.IsLightweight}");
        }

        if (expected.IsVirtual != actual.IsVirtual)
        {
            errors.Add(
                $"COMPONENT_VIRTUAL_STATE_MISMATCH:{expected.InstancePath}");
        }
    }

    private static string NormalizePath(string path)
    {
        return path.Replace('\\', '/');
    }
}

public static class AssemblySharedSourcePlanner
{
    public static IReadOnlyList<AssemblySharedSourceTarget> Group(
        IReadOnlyCollection<AssemblyComponentSnapshot> components)
    {
        ArgumentNullException.ThrowIfNull(components);

        return components
            .GroupBy(
                component => new SharedSourceKey(
                    NormalizePath(component.SourceRelativePath),
                    component.ReferencedConfiguration),
                SharedSourceKeyComparer.Instance)
            .Select(
                group => new AssemblySharedSourceTarget(
                    group.First().SourceRelativePath,
                    group.Key.ReferencedConfiguration,
                    group
                        .Select(component => component.InstancePath)
                        .Order(StringComparer.Ordinal)
                        .ToArray()))
            .OrderBy(
                target => NormalizePath(target.SourceRelativePath),
                StringComparer.OrdinalIgnoreCase)
            .ThenBy(
                target => target.ReferencedConfiguration,
                StringComparer.Ordinal)
            .ToArray();
    }

    private static string NormalizePath(string path)
    {
        return path.Replace('\\', '/');
    }

    private sealed record SharedSourceKey(
        string SourceRelativePath,
        string ReferencedConfiguration);

    private sealed class SharedSourceKeyComparer :
        IEqualityComparer<SharedSourceKey>
    {
        public static SharedSourceKeyComparer Instance { get; } = new();

        public bool Equals(SharedSourceKey? left, SharedSourceKey? right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }
            if (left is null || right is null)
            {
                return false;
            }

            return string.Equals(
                    left.SourceRelativePath,
                    right.SourceRelativePath,
                    StringComparison.OrdinalIgnoreCase) &&
                string.Equals(
                    left.ReferencedConfiguration,
                    right.ReferencedConfiguration,
                    StringComparison.Ordinal);
        }

        public int GetHashCode(SharedSourceKey value)
        {
            return HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(
                    value.SourceRelativePath),
                StringComparer.Ordinal.GetHashCode(
                    value.ReferencedConfiguration));
        }
    }
}

public static class AssemblyWritePlanner
{
    private static readonly HashSet<string> AllowedScopes =
        new(StringComparer.Ordinal)
        {
            "ROOT_ASSEMBLY",
            "SHARED_SOURCE",
        };

    public static IReadOnlyList<AssemblyWriteTarget> Create(
        IReadOnlyCollection<AssemblyParameterBinding> bindings,
        IReadOnlyCollection<AssemblyComponentSnapshot> components)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(components);

        if (bindings.Count == 0)
        {
            throw new InvalidOperationException(
                "At least one assembly parameter binding is required.");
        }

        var targets = new List<AssemblyWriteTarget>();
        foreach (var group in bindings.GroupBy(TargetKey))
        {
            var groupBindings = group
                .OrderBy(binding => binding.ParameterCode, StringComparer.Ordinal)
                .ToArray();
            ValidateBindings(groupBindings);
            var first = groupBindings[0];
            var instancePaths = ResolveInstancePaths(first, components);
            targets.Add(
                new AssemblyWriteTarget(
                    first.Scope,
                    first.SourceRelativePath,
                    first.ReferencedConfiguration,
                    instancePaths,
                    groupBindings));
        }

        return targets
            .OrderBy(target => target.Scope, StringComparer.Ordinal)
            .ThenBy(
                target => NormalizePath(target.SourceRelativePath),
                StringComparer.OrdinalIgnoreCase)
            .ThenBy(
                target => target.ReferencedConfiguration,
                StringComparer.Ordinal)
            .ToArray();
    }

    private static string TargetKey(AssemblyParameterBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        if (!AllowedScopes.Contains(binding.Scope))
        {
            throw new InvalidOperationException(
                $"Unsupported assembly binding scope: {binding.Scope}");
        }
        if (string.IsNullOrWhiteSpace(binding.ParameterCode) ||
            string.IsNullOrWhiteSpace(binding.SourceRelativePath) ||
            string.IsNullOrWhiteSpace(binding.ReferencedConfiguration) ||
            string.IsNullOrWhiteSpace(binding.EquationName))
        {
            throw new InvalidOperationException(
                "Assembly parameter bindings must not contain blank fields.");
        }

        return string.Join(
            '|',
            binding.Scope,
            NormalizePath(binding.SourceRelativePath).ToUpperInvariant(),
            binding.ReferencedConfiguration);
    }

    private static void ValidateBindings(
        IReadOnlyCollection<AssemblyParameterBinding> bindings)
    {
        var duplicateParameter = bindings
            .GroupBy(binding => binding.ParameterCode, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateParameter is not null)
        {
            throw new InvalidOperationException(
                $"Parameter '{duplicateParameter.Key}' is assigned more than once to one model target.");
        }

        var duplicateEquation = bindings
            .GroupBy(binding => binding.EquationName, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateEquation is not null)
        {
            throw new InvalidOperationException(
                $"Equation '{duplicateEquation.Key}' is assigned to multiple parameters.");
        }
    }

    private static string[] ResolveInstancePaths(
        AssemblyParameterBinding binding,
        IReadOnlyCollection<AssemblyComponentSnapshot> components)
    {
        if (string.Equals(
                binding.Scope,
                "ROOT_ASSEMBLY",
                StringComparison.Ordinal))
        {
            return [];
        }

        var matches = components
            .Where(
                component =>
                    string.Equals(
                        NormalizePath(component.SourceRelativePath),
                        NormalizePath(binding.SourceRelativePath),
                        StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(
                        component.ReferencedConfiguration,
                        binding.ReferencedConfiguration,
                        StringComparison.Ordinal))
            .Select(component => component.InstancePath)
            .Order(StringComparer.Ordinal)
            .ToArray();
        if (matches.Length == 0)
        {
            throw new InvalidOperationException(
                $"Shared source binding has no matching component: {binding.SourceRelativePath}|{binding.ReferencedConfiguration}");
        }
        return matches;
    }

    private static string NormalizePath(string path)
    {
        return path.Replace('\\', '/');
    }
}
