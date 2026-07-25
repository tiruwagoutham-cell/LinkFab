using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace LinkFab.SwWorker.Runner;

public static class WasherSpikeSelection
{
    public static IReadOnlyList<string> SelectRepresentativeCaseIds(
        IReadOnlyList<string> caseIds)
    {
        ArgumentNullException.ThrowIfNull(caseIds);

        if (caseIds.Count < 3)
        {
            throw new ArgumentException(
                "At least three cases are required for representative selection.",
                nameof(caseIds));
        }

        return [caseIds[0], caseIds[caseIds.Count / 2], caseIds[^1]];
    }
}

public static partial class WorkDirectoryPolicy
{
    public static void EnsureSafeSegment(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        if (!SafeSegmentPattern().IsMatch(value))
        {
            throw new ArgumentException(
                "Value may contain only ASCII letters, digits, dots, underscores, and hyphens.",
                nameof(value));
        }
    }

    public static string GetTaskDirectory(
        string workRoot,
        string caseId,
        int attempt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        EnsureSafeSegment(caseId);

        if (attempt <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(attempt),
                attempt,
                "Attempt must be greater than zero.");
        }

        var root = Path.GetFullPath(workRoot);
        var taskDirectory = Path.GetFullPath(
            Path.Combine(root, caseId, $"attempt-{attempt:000}"));

        if (!IsWithinRoot(root, taskDirectory))
        {
            throw new ArgumentException(
                "Resolved task directory escaped the configured work root.",
                nameof(caseId));
        }

        return taskDirectory;
    }

    public static bool IsWithinRoot(string root, string candidate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentException.ThrowIfNullOrWhiteSpace(candidate);

        var normalizedRoot = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(root));
        var normalizedCandidate = Path.GetFullPath(candidate);
        var relativePath = Path.GetRelativePath(
            normalizedRoot,
            normalizedCandidate);

        return !Path.IsPathRooted(relativePath) &&
            !string.Equals(relativePath, "..", StringComparison.Ordinal) &&
            !relativePath.StartsWith(
                $"..{Path.DirectorySeparatorChar}",
                StringComparison.Ordinal);
    }

    [GeneratedRegex("^[A-Za-z0-9._-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeSegmentPattern();
}

public static class EquationExpression
{
    public static string WithMillimeterValue(
        string expression,
        decimal millimeterValue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);

        var equalsIndex = expression.IndexOf('=', StringComparison.Ordinal);
        if (equalsIndex <= 0)
        {
            throw new FormatException(
                "SolidWorks equation expression must contain a target and '='.");
        }

        var target = expression[..equalsIndex].Trim();
        if (target.Length == 0)
        {
            throw new FormatException(
                "SolidWorks equation expression has an empty target.");
        }

        var formattedValue = millimeterValue.ToString(
            "0.############################",
            CultureInfo.InvariantCulture);
        return $"{target} = {formattedValue}mm";
    }

    public static string GetTarget(string expression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);

        var equalsIndex = expression.IndexOf('=', StringComparison.Ordinal);
        if (equalsIndex <= 0)
        {
            throw new FormatException(
                "SolidWorks equation expression must contain a target and '='.");
        }

        return expression[..equalsIndex].Trim();
    }
}

public static class ConfigurationActivation
{
    public static bool RequiresSwitch(
        string activeConfiguration,
        string requestedConfiguration)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(activeConfiguration);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestedConfiguration);

        return !string.Equals(
            activeConfiguration,
            requestedConfiguration,
            StringComparison.Ordinal);
    }
}

public sealed record DiscoveredEquation(
    int Index,
    string Target,
    string Expression,
    bool IsGlobalVariable,
    double ValueInternal);

public static class EquationBindingValidator
{
    public static IReadOnlyDictionary<string, DiscoveredEquation>
        ResolveExactUniqueTargets(
            IReadOnlyCollection<DiscoveredEquation> discovered,
            IReadOnlyDictionary<string, string> requestedBindings)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        ArgumentNullException.ThrowIfNull(requestedBindings);

        var resolved = new Dictionary<string, DiscoveredEquation>(
            StringComparer.Ordinal);

        foreach (var binding in requestedBindings)
        {
            var matches = discovered
                .Where(
                    equation => string.Equals(
                        equation.Target,
                        binding.Value,
                        StringComparison.Ordinal))
                .ToArray();

            if (matches.Length != 1)
            {
                throw new InvalidOperationException(
                    $"Binding '{binding.Key}' target '{binding.Value}' matched {matches.Length} equations; exactly one is required.");
            }

            resolved.Add(binding.Key, matches[0]);
        }

        var duplicateTarget = resolved
            .GroupBy(item => item.Value.Index)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateTarget is not null)
        {
            throw new InvalidOperationException(
                $"Equation index {duplicateTarget.Key} is assigned to multiple parameters.");
        }

        return resolved;
    }
}

public static class ReadbackValidation
{
    public static bool IsWithinTolerance(
        decimal expected,
        decimal actual,
        decimal tolerance)
    {
        if (tolerance < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(tolerance),
                tolerance,
                "Tolerance must not be negative.");
        }

        return Math.Abs(expected - actual) <= tolerance;
    }
}

public static partial class StepArtifactFingerprint
{
    public static string ComputeDataSha256(string stepContent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stepContent);

        const string fileStart = "ISO-10303-21;";
        const string dataStart = "DATA;";
        const string fileEnd = "END-ISO-10303-21;";
        if (!stepContent.TrimStart().StartsWith(
                fileStart,
                StringComparison.Ordinal) ||
            !stepContent.TrimEnd().EndsWith(fileEnd, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "STEP artifact is missing its ISO-10303-21 envelope.");
        }

        var dataIndex = stepContent.IndexOf(dataStart, StringComparison.Ordinal);
        if (dataIndex < 0)
        {
            throw new InvalidDataException(
                "STEP artifact is missing its DATA section.");
        }

        var dataEndIndex = stepContent.IndexOf(
            "ENDSEC;",
            dataIndex,
            StringComparison.Ordinal);
        if (dataEndIndex < 0)
        {
            throw new InvalidDataException(
                "STEP artifact has an unterminated DATA section.");
        }

        var canonicalEntities = stepContent[
                (dataIndex + dataStart.Length)..dataEndIndex]
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => EntityAssignmentPrefixPattern().IsMatch(line))
            .Select(
                line => EntityAssignmentPrefixPattern().Replace(
                    line,
                    string.Empty))
            .Where(
                expression =>
                    !NonDeterministicEntityPattern().IsMatch(expression))
            .Select(
                expression => EntityReferencePattern().Replace(
                    expression,
                    "#REF"))
            .Order(StringComparer.Ordinal)
            .ToArray();
        if (canonicalEntities.Length == 0)
        {
            throw new InvalidDataException(
                "STEP artifact DATA section has no entities.");
        }

        var normalizedData = string.Join('\n', canonicalEntities);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalizedData));
        return $"sha256:{Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    [GeneratedRegex("^#\\d+\\s*=\\s*", RegexOptions.CultureInvariant)]
    private static partial Regex EntityAssignmentPrefixPattern();

    [GeneratedRegex("#\\d+", RegexOptions.CultureInvariant)]
    private static partial Regex EntityReferencePattern();

    [GeneratedRegex(
        "^(CALENDAR_DATE|LOCAL_TIME|DATE_AND_TIME|COORDINATED_UNIVERSAL_TIME_OFFSET)\\s*\\(",
        RegexOptions.CultureInvariant)]
    private static partial Regex NonDeterministicEntityPattern();
}

public sealed record SpikeAttemptSummary(
    string CaseId,
    string ModelName,
    IReadOnlyDictionary<string, decimal> Readbacks,
    string StepDataSha256);

public static class WasherSpikeConsistency
{
    public static void EnsureEquivalent(
        SpikeAttemptSummary first,
        SpikeAttemptSummary second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        if (!string.Equals(first.CaseId, second.CaseId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Attempt case IDs differ.");
        }
        if (!string.Equals(
            first.ModelName,
            second.ModelName,
            StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Attempt model names differ.");
        }
        if (!string.Equals(
            first.StepDataSha256,
            second.StepDataSha256,
            StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Attempt STEP DATA fingerprints differ.");
        }
        if (first.Readbacks.Count != second.Readbacks.Count ||
            first.Readbacks.Any(
                item =>
                    !second.Readbacks.TryGetValue(item.Key, out var value) ||
                    value != item.Value))
        {
            throw new InvalidOperationException("Attempt readbacks differ.");
        }
    }
}

public static class ShutdownWaitPolicy
{
    public static bool WaitUntil(
        Func<bool> hasExited,
        int maxAttempts,
        Action pause)
    {
        ArgumentNullException.ThrowIfNull(hasExited);
        ArgumentNullException.ThrowIfNull(pause);

        if (maxAttempts <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxAttempts),
                maxAttempts,
                "Maximum attempts must be greater than zero.");
        }

        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            if (hasExited())
            {
                return true;
            }

            if (attempt < maxAttempts - 1)
            {
                pause();
            }
        }

        return false;
    }
}
