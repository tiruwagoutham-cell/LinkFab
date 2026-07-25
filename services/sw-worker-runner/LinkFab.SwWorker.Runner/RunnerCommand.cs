using System.Security.Cryptography;
using System.Text.Json;

namespace LinkFab.SwWorker.Runner;

public static class RunnerCommand
{
    public static int Execute(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args.Length == 0)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.InvalidArguments,
                "Usage: discover ... | discover-assembly ... | run-case ... | run-assembly-case ...");
        }

        return args[0] switch
        {
            "discover" => ExecuteDiscovery(args[1..]),
            "discover-assembly" => ExecuteAssemblyDiscovery(args[1..]),
            "run-case" => ExecuteCase(args[1..]),
            "run-assembly-case" => ExecuteAssemblyCase(args[1..]),
            _ => throw new RunnerFailureException(
                RunnerErrorCodes.InvalidArguments,
                $"Unknown command: {args[0]}"),
        };
    }

    private static int ExecuteDiscovery(string[] args)
    {
        var options = ParseOptions(
            args,
            ["source", "work-root", "output", "run-id"]);
        var sourcePath = RequirePath(options, "source");
        var workRoot = RequirePath(options, "work-root");
        var outputPath = RequirePath(options, "output");
        var runId = options.GetValueOrDefault("run-id") ??
            $"discovery-{DateTimeOffset.UtcNow:yyyyMMddTHHmmssfffZ}";

        if (!File.Exists(sourcePath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.SourceNotFound,
                $"Source part does not exist: {sourcePath}");
        }

        var taskDirectory = WorkDirectoryPolicy.GetTaskDirectory(
            workRoot,
            runId,
            1);
        if (Directory.Exists(taskDirectory))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.WorkDirectoryExists,
                $"Task directory already exists: {taskDirectory}");
        }

        var normalizedOutputPath = Path.GetFullPath(outputPath);
        if (!WorkDirectoryPolicy.IsWithinRoot(workRoot, normalizedOutputPath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.UnsafePath,
                "Discovery receipt output must remain inside the configured work root.");
        }

        Directory.CreateDirectory(taskDirectory);
        var workingCopyPath = Path.Combine(
            taskDirectory,
            Path.GetFileName(sourcePath));
        File.Copy(sourcePath, workingCopyPath, overwrite: false);

        var startedAt = DateTimeOffset.UtcNow;
        var sourceChecksum = ComputeSha256(sourcePath);
        var workingCopyChecksum = ComputeSha256(workingCopyPath);
        if (!string.Equals(
            sourceChecksum,
            workingCopyChecksum,
            StringComparison.Ordinal))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.DiscoveryFailed,
                "Working copy checksum does not match the immutable source.");
        }

        var result = SolidWorksPartDiscovery.Discover(workingCopyPath);
        var receipt = new PartDiscoveryReceipt(
            "linkfab-sw-part-discovery.v1",
            runId,
            startedAt,
            DateTimeOffset.UtcNow,
            sourceChecksum,
            workingCopyChecksum,
            result.SolidWorksRevision,
            result.DocumentType,
            result.ActiveConfiguration,
            result.Configurations,
            result.OpenError,
            result.OpenWarning);

        var outputDirectory = Path.GetDirectoryName(normalizedOutputPath);
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.InvalidArguments,
                "Discovery receipt output must have a parent directory.");
        }

        Directory.CreateDirectory(outputDirectory);
        File.WriteAllText(
            normalizedOutputPath,
            JsonSerializer.Serialize(receipt, RunnerJson.Options));
        Console.WriteLine(
            JsonSerializer.Serialize(
                new
                {
                    status = "SUCCEEDED",
                    receipt.Schema,
                    receipt.RunId,
                    outputPath = normalizedOutputPath,
                },
                RunnerJson.Options));
        return 0;
    }

    private static int ExecuteAssemblyDiscovery(string[] args)
    {
        var options = ParseOptions(
            args,
            [
                "package",
                "package-root",
                "work-root",
                "output",
                "run-id",
            ]);
        var packagePath = RequirePath(options, "package");
        var packageRoot = RequirePath(options, "package-root");
        var workRoot = RequirePath(options, "work-root");
        var outputPath = RequirePath(options, "output");
        var runId = RequireValue(options, "run-id");

        if (!File.Exists(packagePath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.SourceNotFound,
                $"Assembly acceptance package does not exist: {packagePath}");
        }
        if (!Directory.Exists(packageRoot))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.SourceNotFound,
                $"Assembly package root does not exist: {packageRoot}");
        }
        if (!WorkDirectoryPolicy.IsWithinRoot(workRoot, outputPath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.UnsafePath,
                "Assembly discovery output must remain inside the configured work root.");
        }
        if (File.Exists(outputPath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.WorkDirectoryExists,
                $"Assembly discovery output already exists: {outputPath}");
        }

        var plan = AssemblyDiscoveryPlanLoader.Load(
            packagePath,
            packageRoot);
        var taskDirectory = WorkDirectoryPolicy.GetTaskDirectory(
            workRoot,
            runId,
            1);
        if (Directory.Exists(taskDirectory))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.WorkDirectoryExists,
                $"Task directory already exists: {taskDirectory}");
        }

        var startedAt = DateTimeOffset.UtcNow;
        var workingPackageRoot = Path.Combine(taskDirectory, "package");
        Directory.CreateDirectory(workingPackageRoot);
        var files = CopyAssemblyPackage(plan, workingPackageRoot);
        var discovery = SolidWorksAssemblyDiscovery.Discover(
            plan,
            workingPackageRoot);
        var status = discovery.Errors.Count == 0
            ? "PASSED"
            : "FAILED";
        var receipt = new AssemblyDiscoveryReceipt(
            "linkfab-sw-assembly-discovery.v1",
            "LF-P0-007",
            runId,
            startedAt,
            DateTimeOffset.UtcNow,
            status,
            discovery.SolidWorksRevision,
            discovery.DocumentType,
            discovery.RootConfiguration,
            discovery.OpenError,
            discovery.OpenWarning,
            files,
            discovery.RootEquations,
            discovery.Components,
            discovery.SharedSources,
            new AssemblyExpectationComparison(
                status,
                discovery.Errors),
            discovery.Errors);

        var outputDirectory = Path.GetDirectoryName(outputPath)
            ?? throw new RunnerFailureException(
                RunnerErrorCodes.InvalidArguments,
                "Assembly discovery output must have a parent directory.");
        Directory.CreateDirectory(outputDirectory);
        File.WriteAllText(
            outputPath,
            JsonSerializer.Serialize(receipt, RunnerJson.Options));
        Console.WriteLine(
            JsonSerializer.Serialize(
                new
                {
                    status,
                    receipt.Schema,
                    receipt.RunId,
                    componentCount = receipt.Components.Count,
                    sharedSourceCount = receipt.SharedSources.Count,
                    outputPath,
                },
                RunnerJson.Options));
        return string.Equals(
            status,
            "PASSED",
            StringComparison.Ordinal)
            ? 0
            : 2;
    }

    private static int ExecuteCase(string[] args)
    {
        var options = ParseOptions(
            args,
            ["package", "case-id", "attempt", "work-root", "receipt"]);
        var packagePath = RequirePath(options, "package");
        var caseId = RequireValue(options, "case-id");
        var workRoot = RequirePath(options, "work-root");
        var receiptPath = RequirePath(options, "receipt");
        var attemptText = RequireValue(options, "attempt");
        if (!int.TryParse(
                attemptText,
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out var attempt) ||
            attempt <= 0)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.InvalidArguments,
                "--attempt must be a positive integer.");
        }

        if (!File.Exists(packagePath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.SourceNotFound,
                $"Acceptance package does not exist: {packagePath}");
        }

        var plan = WasherSpikePlanLoader.Load(packagePath, caseId);
        if (!File.Exists(plan.SourcePath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.SourceNotFound,
                $"Source part does not exist: {plan.SourcePath}");
        }
        if (!WorkDirectoryPolicy.IsWithinRoot(workRoot, receiptPath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.UnsafePath,
                "Spike receipt output must remain inside the configured work root.");
        }

        var taskDirectory = WorkDirectoryPolicy.GetTaskDirectory(
            workRoot,
            caseId,
            attempt);
        if (Directory.Exists(taskDirectory))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.WorkDirectoryExists,
                $"Task directory already exists: {taskDirectory}");
        }

        Directory.CreateDirectory(taskDirectory);
        var workingCopyPath = Path.Combine(
            taskDirectory,
            Path.GetFileName(plan.SourcePath));
        File.Copy(plan.SourcePath, workingCopyPath, overwrite: false);
        var sourceChecksum = ComputeSha256(plan.SourcePath);
        var workingCopyChecksum = ComputeSha256(workingCopyPath);
        if (!string.Equals(
                sourceChecksum,
                plan.SourceChecksum,
                StringComparison.Ordinal) ||
            !string.Equals(
                sourceChecksum,
                workingCopyChecksum,
                StringComparison.Ordinal))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.PackageInvalid,
                "Acceptance, source, and working-copy checksums do not match.");
        }

        var startedAt = DateTimeOffset.UtcNow;
        var receipt = SolidWorksPartSpike.Execute(
            plan,
            workingCopyPath,
            workingCopyChecksum,
            taskDirectory,
            attempt,
            startedAt);
        var receiptDirectory = Path.GetDirectoryName(receiptPath)
            ?? throw new RunnerFailureException(
                RunnerErrorCodes.InvalidArguments,
                "Spike receipt output must have a parent directory.");
        Directory.CreateDirectory(receiptDirectory);
        File.WriteAllText(
            receiptPath,
            JsonSerializer.Serialize(receipt, RunnerJson.Options));
        Console.WriteLine(
            JsonSerializer.Serialize(
                new
                {
                    status = receipt.Status,
                    receipt.Schema,
                    receipt.RunId,
                    receiptPath,
                },
                RunnerJson.Options));
        return 0;
    }

    private static int ExecuteAssemblyCase(string[] args)
    {
        var options = ParseOptions(
            args,
            [
                "package",
                "package-root",
                "spike-plan",
                "matrix",
                "case-id",
                "attempt",
                "work-root",
                "receipt",
            ]);
        var packagePath = RequirePath(options, "package");
        var packageRoot = RequirePath(options, "package-root");
        var spikePlanPath = RequirePath(options, "spike-plan");
        var matrixPath = RequirePath(options, "matrix");
        var caseId = RequireValue(options, "case-id");
        var workRoot = RequirePath(options, "work-root");
        var receiptPath = RequirePath(options, "receipt");
        var attemptText = RequireValue(options, "attempt");
        if (!int.TryParse(
                attemptText,
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out var attempt) ||
            attempt <= 0)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.InvalidArguments,
                "--attempt must be a positive integer.");
        }

        if (!File.Exists(packagePath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.SourceNotFound,
                $"Assembly acceptance package does not exist: {packagePath}");
        }
        if (!Directory.Exists(packageRoot))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.SourceNotFound,
                $"Assembly package root does not exist: {packageRoot}");
        }
        if (!WorkDirectoryPolicy.IsWithinRoot(workRoot, receiptPath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.UnsafePath,
                "Assembly spike receipt must remain inside the configured work root.");
        }

        var assemblyPlan = AssemblyDiscoveryPlanLoader.Load(
            packagePath,
            packageRoot);
        var spikePlan = AssemblySpikePlanLoader.Load(
            assemblyPlan,
            spikePlanPath,
            matrixPath,
            caseId);
        var taskDirectory = WorkDirectoryPolicy.GetTaskDirectory(
            workRoot,
            caseId,
            attempt);
        if (Directory.Exists(taskDirectory))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.WorkDirectoryExists,
                $"Task directory already exists: {taskDirectory}");
        }
        if (File.Exists(receiptPath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.WorkDirectoryExists,
                $"Assembly spike receipt already exists: {receiptPath}");
        }

        var startedAt = DateTimeOffset.UtcNow;
        var workingPackageRoot = Path.Combine(taskDirectory, "package");
        Directory.CreateDirectory(workingPackageRoot);
        var files = CopyAssemblyPackage(
            assemblyPlan,
            workingPackageRoot);
        var discovery = SolidWorksAssemblyDiscovery.Discover(
            assemblyPlan,
            workingPackageRoot);
        if (discovery.Errors.Count != 0)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.AssemblyExpectationMismatch,
                $"Assembly mutation was blocked by discovery: {string.Join(", ", discovery.Errors)}");
        }

        var receipt = SolidWorksAssemblySpike.Execute(
            spikePlan,
            workingPackageRoot,
            files,
            discovery,
            attempt,
            startedAt);
        var receiptDirectory = Path.GetDirectoryName(receiptPath)
            ?? throw new RunnerFailureException(
                RunnerErrorCodes.InvalidArguments,
                "Assembly spike receipt must have a parent directory.");
        Directory.CreateDirectory(receiptDirectory);
        File.WriteAllText(
            receiptPath,
            JsonSerializer.Serialize(receipt, RunnerJson.Options));
        Console.WriteLine(
            JsonSerializer.Serialize(
                new
                {
                    status = receipt.Status,
                    receipt.Schema,
                    receipt.RunId,
                    receipt.ComponentCount,
                    receipt.SharedSourceCount,
                    receiptPath,
                },
                RunnerJson.Options));
        return 0;
    }

    private static Dictionary<string, string> ParseOptions(
        string[] args,
        IReadOnlyCollection<string> allowedOptions)
    {
        if (args.Length % 2 != 0)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.InvalidArguments,
                "Every option must have a value.");
        }

        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < args.Length; index += 2)
        {
            var option = args[index];
            if (!option.StartsWith("--", StringComparison.Ordinal) ||
                option.Length == 2)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.InvalidArguments,
                    $"Invalid option: {option}");
            }

            var key = option[2..];
            if (!options.TryAdd(key, args[index + 1]))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.InvalidArguments,
                    $"Duplicate option: {option}");
            }
        }

        var unknownOption = options.Keys.FirstOrDefault(
            key => !allowedOptions.Contains(key, StringComparer.Ordinal));
        if (unknownOption is not null)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.InvalidArguments,
                $"Unknown option: --{unknownOption}");
        }

        return options;
    }

    private static string RequireValue(
        Dictionary<string, string> options,
        string key)
    {
        if (!options.TryGetValue(key, out var value) ||
            string.IsNullOrWhiteSpace(value))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.InvalidArguments,
                $"Missing required option: --{key}");
        }

        return value;
    }

    private static string RequirePath(
        Dictionary<string, string> options,
        string key)
    {
        return Path.GetFullPath(RequireValue(options, key));
    }

    private static string ComputeSha256(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        var hash = SHA256.HashData(stream);
        return $"sha256:{Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    private static List<AssemblyFileVerification> CopyAssemblyPackage(
        AssemblyDiscoveryPlan plan,
        string workingPackageRoot)
    {
        var verifications = new List<AssemblyFileVerification>(
            plan.Files.Count);
        foreach (var file in plan.Files)
        {
            var sourcePath = Path.GetFullPath(
                Path.Combine(plan.PackageRoot, file.RelativePath));
            var destinationPath = Path.GetFullPath(
                Path.Combine(workingPackageRoot, file.RelativePath));
            if (!WorkDirectoryPolicy.IsWithinRoot(
                    plan.PackageRoot,
                    sourcePath) ||
                !WorkDirectoryPolicy.IsWithinRoot(
                    workingPackageRoot,
                    destinationPath))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.UnsafePath,
                    $"Assembly package file escaped its root: {file.RelativePath}");
            }
            if (!File.Exists(sourcePath))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.AssemblyDependencyUnresolved,
                    $"Assembly package file is missing: {file.RelativePath}");
            }

            var sourceInfo = new FileInfo(sourcePath);
            var sourceChecksum = ComputeSha256(sourcePath);
            if (sourceInfo.Length != file.SizeBytes ||
                !string.Equals(
                    sourceChecksum,
                    file.Checksum,
                    StringComparison.Ordinal))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.PackageInvalid,
                    $"Assembly package file drifted: {file.RelativePath}");
            }

            var destinationDirectory = Path.GetDirectoryName(destinationPath)
                ?? throw new RunnerFailureException(
                    RunnerErrorCodes.InvalidArguments,
                    $"Assembly destination has no parent: {file.RelativePath}");
            Directory.CreateDirectory(destinationDirectory);
            File.Copy(sourcePath, destinationPath, overwrite: false);
            var workingCopyChecksum = ComputeSha256(destinationPath);
            if (!string.Equals(
                    sourceChecksum,
                    workingCopyChecksum,
                    StringComparison.Ordinal))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.PackageInvalid,
                    $"Assembly working copy checksum mismatch: {file.RelativePath}");
            }

            verifications.Add(
                new AssemblyFileVerification(
                    file.RelativePath,
                    sourceInfo.Length,
                    sourceChecksum,
                    workingCopyChecksum));
        }

        return verifications;
    }
}
