using System.Globalization;
using SolidWorks.Interop.sldworks;

namespace LinkFab.SwWorker.Runner;

public static class SolidWorksPartDiscovery
{
    public static DiscoveryResult Discover(string workingCopyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workingCopyPath);

        try
        {
            using var session = SolidWorksSession.Start();
            var openResult = session.OpenPart(workingCopyPath, readOnly: true);
            var document = openResult.Document;
            var configurationNames = ReadConfigurationNames(document);
            var activeConfiguration = ReadActiveConfiguration(document);
            var configurations = new List<DiscoveredConfiguration>(
                configurationNames.Length);

            foreach (var configurationName in configurationNames)
            {
                if (ConfigurationActivation.RequiresSwitch(
                        activeConfiguration,
                        configurationName) &&
                    !document.ShowConfiguration2(configurationName))
                {
                    throw new RunnerFailureException(
                        RunnerErrorCodes.DiscoveryFailed,
                        $"SolidWorks could not activate configuration '{configurationName}'.");
                }

                activeConfiguration = configurationName;
                configurations.Add(
                    new DiscoveredConfiguration(
                        configurationName,
                        ReadEquations(document)));
            }

            return new DiscoveryResult(
                session.Application.RevisionNumber(),
                document.GetType(),
                activeConfiguration,
                configurations,
                openResult.OpenError,
                openResult.OpenWarning);
        }
        catch (RunnerFailureException)
        {
            throw;
        }
        catch (System.Runtime.InteropServices.COMException exception)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.DiscoveryFailed,
                $"SolidWorks COM discovery failed: 0x{exception.HResult:X8} {exception.Message}",
                exception);
        }
    }

    internal static string[] ReadConfigurationNames(
        ModelDoc2 document)
    {
        var value = document.GetConfigurationNames();
        if (value is not Array configurationArray)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.DiscoveryFailed,
                "SolidWorks returned no configuration array.");
        }

        var names = configurationArray
            .Cast<object>()
            .Select(item => Convert.ToString(item, CultureInfo.InvariantCulture))
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Cast<string>()
            .ToArray();
        if (names.Length == 0)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.DiscoveryFailed,
                "SolidWorks part has no configurations.");
        }

        return names;
    }

    internal static string ReadActiveConfiguration(ModelDoc2 document)
    {
        ConfigurationManager? manager = null;
        Configuration? activeConfiguration = null;

        try
        {
            manager = document.ConfigurationManager;
            activeConfiguration = manager.ActiveConfiguration;
            return activeConfiguration.Name;
        }
        finally
        {
            ComObject.Release(activeConfiguration);
            ComObject.Release(manager);
        }
    }

    internal static List<DiscoveredEquation> ReadEquations(
        ModelDoc2 document)
    {
        EquationMgr? equationManager = null;

        try
        {
            equationManager = document.GetEquationMgr();
            return SolidWorksEquationReader.Read(equationManager);
        }
        finally
        {
            ComObject.Release(equationManager);
        }
    }
}

internal static class SolidWorksEquationReader
{
    public static List<DiscoveredEquation> Read(EquationMgr equationManager)
    {
        var count = equationManager.GetCount();
        var equations = new List<DiscoveredEquation>(count);
        for (var index = 0; index < count; index++)
        {
            var expression = equationManager.Equation[index];
            equations.Add(
                new DiscoveredEquation(
                    index,
                    EquationExpression.GetTarget(expression),
                    expression,
                    equationManager.GlobalVariable[index],
                    equationManager.Value[index]));
        }

        return equations;
    }
}

public sealed record DiscoveryResult(
    string SolidWorksRevision,
    int DocumentType,
    string ActiveConfiguration,
    IReadOnlyList<DiscoveredConfiguration> Configurations,
    int OpenError,
    int OpenWarning);
