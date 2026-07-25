using System.Security.Cryptography;

namespace LinkFab.SwWorker.Runner;

internal static class StepArtifactInspector
{
    public static SpikeArtifact Inspect(
        string stepPath,
        int saveError,
        int saveWarning)
    {
        if (!File.Exists(stepPath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.ArtifactInvalid,
                "SolidWorks reported success but the STEP artifact is missing.");
        }

        var fileInfo = new FileInfo(stepPath);
        if (fileInfo.Length == 0)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.ArtifactInvalid,
                "SolidWorks produced an empty STEP artifact.");
        }

        string dataSha256;
        try
        {
            dataSha256 = StepArtifactFingerprint.ComputeDataSha256(
                File.ReadAllText(stepPath));
        }
        catch (InvalidDataException exception)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.ArtifactInvalid,
                exception.Message,
                exception);
        }

        using var stream = File.OpenRead(stepPath);
        var hash = SHA256.HashData(stream);
        var sha256 = $"sha256:{Convert.ToHexString(hash).ToLowerInvariant()}";
        return new SpikeArtifact(
            "STEP",
            fileInfo.Name,
            fileInfo.Length,
            sha256,
            dataSha256,
            saveError,
            saveWarning,
            new SpikeArtifactValidation("VALID"));
    }
}
