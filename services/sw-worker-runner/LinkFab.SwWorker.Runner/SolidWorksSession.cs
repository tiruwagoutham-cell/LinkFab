using System.Diagnostics;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace LinkFab.SwWorker.Runner;

internal sealed class SolidWorksSession : IDisposable
{
    private ModelDoc2? document;
    private string? documentTitle;
    private bool disposed;
    private readonly IReadOnlyList<int> ownedProcessIds;

    private SolidWorksSession(
        ISldWorks application,
        IReadOnlyList<int> ownedProcessIds)
    {
        Application = application;
        this.ownedProcessIds = ownedProcessIds;
    }

    public ISldWorks Application { get; }

    public static SolidWorksSession Start()
    {
        EnsureNoExistingSession();

        try
        {
            var applicationType = Type.GetTypeFromProgID(
                "SldWorks.Application",
                throwOnError: true)
                ?? throw new InvalidOperationException(
                    "SldWorks.Application ProgID resolved to null.");
            var application = Activator.CreateInstance(applicationType)
                as ISldWorks;
            if (application is null)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.SolidWorksStartupFailed,
                    "SldWorks.Application did not return ISldWorks.");
            }

            application.Visible = false;
            application.UserControl = false;
            return new SolidWorksSession(
                application,
                GetSolidWorksProcessIds());
        }
        catch (RunnerFailureException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.SolidWorksStartupFailed,
                $"Could not activate SldWorks.Application: {exception.Message}",
                exception);
        }
    }

    public OpenPartResult OpenPart(string path, bool readOnly)
    {
        return OpenDocument(
            path,
            readOnly,
            swDocumentTypes_e.swDocPART);
    }

    public OpenPartResult OpenAssembly(string path, bool readOnly)
    {
        return OpenDocument(
            path,
            readOnly,
            swDocumentTypes_e.swDocASSEMBLY);
    }

    private OpenPartResult OpenDocument(
        string path,
        bool readOnly,
        swDocumentTypes_e documentType)
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        if (document is not null)
        {
            throw new InvalidOperationException(
                "A SolidWorksSession can open only one document.");
        }

        IDocumentSpecification? specification = null;
        try
        {
            var documentDirectory = Path.GetDirectoryName(
                Path.GetFullPath(path));
            if (string.IsNullOrWhiteSpace(documentDirectory) ||
                !Application.SetCurrentWorkingDirectory(documentDirectory))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.DocumentOpenFailed,
                    $"SolidWorks could not set the current working directory for: {path}");
            }

            specification = (IDocumentSpecification)Application.GetOpenDocSpec(
                path);
            specification.DocumentType = (int)documentType;
            specification.Silent = true;
            specification.ReadOnly = readOnly;

            document = Application.OpenDoc7(specification);
            var openError = specification.Error;
            var openWarning = specification.Warning;
            if (document is null)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.DocumentOpenFailed,
                    $"SolidWorks OpenDoc7 returned null. Error={openError}, Warning={openWarning}.");
            }

            documentTitle = document.GetTitle();
            return new OpenPartResult(document, openError, openWarning);
        }
        finally
        {
            ComObject.Release(specification);
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        if (!string.IsNullOrWhiteSpace(documentTitle))
        {
            try
            {
                Application.CloseDoc(documentTitle);
            }
            catch (COMException)
            {
            }
        }

        ComObject.Release(document);
        document = null;

        try
        {
            Application.ExitApp();
        }
        catch (COMException)
        {
        }

        ComObject.Release(Application);
        GC.Collect();
        GC.WaitForPendingFinalizers();

        if (!ShutdownWaitPolicy.WaitUntil(
                OwnedProcessesHaveExited,
                maxAttempts: 60,
                () => Thread.Sleep(TimeSpan.FromMilliseconds(500))))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.ShutdownTimeout,
                $"SolidWorks did not exit within 30 seconds. Process IDs: {string.Join(", ", ownedProcessIds)}.");
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    private static void EnsureNoExistingSession()
    {
        var processes = Process.GetProcessesByName("SLDWORKS");
        try
        {
            if (processes.Length > 0)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.ExistingSessionDetected,
                    "An existing SLDWORKS process was detected. The isolated Runner will not attach to or close it.");
            }
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    private static int[] GetSolidWorksProcessIds()
    {
        var processes = Process.GetProcessesByName("SLDWORKS");
        try
        {
            return processes.Select(process => process.Id).ToArray();
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    private bool OwnedProcessesHaveExited()
    {
        foreach (var processId in ownedProcessIds)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                if (!process.HasExited)
                {
                    return false;
                }
            }
            catch (ArgumentException)
            {
            }
        }

        return true;
    }
}

internal static class ComObject
{
    public static void Release(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
        {
            _ = Marshal.FinalReleaseComObject(value);
        }
    }
}

internal sealed record OpenPartResult(
    ModelDoc2 Document,
    int OpenError,
    int OpenWarning);
