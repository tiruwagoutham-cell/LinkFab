using System.Text.Json;

namespace LinkFab.SwWorker.Runner;

public static class ProgramEntry
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            return RunnerCommand.Execute(args);
        }
        catch (RunnerFailureException exception)
        {
            WriteFailure(exception.Code, exception.Message);
            return 2;
        }
        catch (Exception exception)
        {
            WriteFailure(RunnerErrorCodes.Unhandled, exception.ToString());
            return 3;
        }
    }

    private static void WriteFailure(string code, string message)
    {
        var failure = new RunnerFailure("linkfab-sw-runner-failure.v1", code, message);
        Console.Error.WriteLine(JsonSerializer.Serialize(failure, RunnerJson.Options));
    }
}
