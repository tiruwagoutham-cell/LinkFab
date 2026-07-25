using System.Globalization;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace LinkFab.SwWorker.Runner;

internal static class SolidWorksPartSpike
{
    public static PartSpikeReceipt Execute(
        WasherSpikePlan plan,
        string workingCopyPath,
        string workingCopyChecksum,
        string taskDirectory,
        int attempt,
        DateTimeOffset startedAt)
    {
        SolidWorksSession? session = null;
        EquationMgr? equationManager = null;
        ModelDocExtension? extension = null;

        try
        {
            session = SolidWorksSession.Start();
            var openResult = session.OpenPart(workingCopyPath, readOnly: false);
            if (openResult.OpenError != 0)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.DocumentOpenFailed,
                    $"SolidWorks opened the part with Error={openResult.OpenError}, Warning={openResult.OpenWarning}.");
            }

            var document = openResult.Document;
            var activeConfiguration =
                SolidWorksPartDiscovery.ReadActiveConfiguration(document);
            if (ConfigurationActivation.RequiresSwitch(
                    activeConfiguration,
                    plan.Configuration) &&
                !document.ShowConfiguration2(plan.Configuration))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.BindingInvalid,
                    $"SolidWorks could not activate configuration '{plan.Configuration}'.");
            }

            equationManager = document.GetEquationMgr();
            var discovered = SolidWorksEquationReader.Read(equationManager);
            var requestedBindings = plan.Parameters.ToDictionary(
                parameter => parameter.ParameterCode,
                parameter => parameter.Binding.EquationName,
                StringComparer.Ordinal);
            IReadOnlyDictionary<string, DiscoveredEquation> resolvedBindings;
            try
            {
                resolvedBindings =
                    EquationBindingValidator.ResolveExactUniqueTargets(
                        discovered,
                        requestedBindings);
            }
            catch (InvalidOperationException exception)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.BindingInvalid,
                    exception.Message,
                    exception);
            }

            var writes = new List<SpikeWrite>(plan.Parameters.Count);
            foreach (var parameter in plan.Parameters)
            {
                var equation = resolvedBindings[parameter.ParameterCode];
                var beforeExpression = equationManager.Equation[equation.Index];
                var appliedExpression = EquationExpression.WithMillimeterValue(
                    beforeExpression,
                    parameter.RequestedValue);
                equationManager.Equation[equation.Index] = appliedExpression;
                if (equationManager.Status != equation.Index)
                {
                    throw new RunnerFailureException(
                        RunnerErrorCodes.EquationWriteFailed,
                        $"SolidWorks rejected {parameter.ParameterCode} at equation index {equation.Index}.");
                }

                writes.Add(
                    new SpikeWrite(
                        $"write-{parameter.ParameterCode.ToLowerInvariant()}",
                        parameter.ParameterCode,
                        parameter.Binding,
                        parameter.RequestedValue,
                        0,
                        "mm",
                        parameter.ReadbackTolerance,
                        equation.Index,
                        beforeExpression,
                        appliedExpression,
                        string.Empty,
                        "PENDING_READBACK"));
            }

            if (!document.EditRebuild3())
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.RebuildFailed,
                    "SolidWorks EditRebuild3 returned false.");
            }

            for (var index = 0; index < writes.Count; index++)
            {
                var write = writes[index];
                var readbackExpression =
                    equationManager.Equation[write.EquationIndex];
                var readbackValue = Convert.ToDecimal(
                    equationManager.Value[write.EquationIndex],
                    CultureInfo.InvariantCulture);
                if (equationManager.Status != write.EquationIndex)
                {
                    throw new RunnerFailureException(
                        RunnerErrorCodes.ReadbackMismatch,
                        $"SolidWorks could not read equation index {write.EquationIndex}.");
                }
                if (!ReadbackValidation.IsWithinTolerance(
                    plan.Parameters[index].ExpectedReadback,
                    readbackValue,
                    write.Tolerance))
                {
                    throw new RunnerFailureException(
                        RunnerErrorCodes.ReadbackMismatch,
                        $"{write.ParameterCode} expected {plan.Parameters[index].ExpectedReadback}mm but read back {readbackValue}mm.");
                }

                writes[index] = write with
                {
                    ReadbackValue = readbackValue,
                    ReadbackExpression = readbackExpression,
                    Status = "APPLIED",
                };
            }

            var artifactsDirectory = Path.Combine(taskDirectory, "artifacts");
            Directory.CreateDirectory(artifactsDirectory);
            WorkDirectoryPolicy.EnsureSafeSegment(plan.ExpectedModelName);
            var stepPath = Path.Combine(
                artifactsDirectory,
                $"{plan.ExpectedModelName}.step");

            var activateError = 0;
            _ = session.Application.ActivateDoc3(
                document.GetTitle(),
                false,
                (int)swRebuildOnActivation_e.swDontRebuildActiveDoc,
                ref activateError);
            if (activateError != 0)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.ExportFailed,
                    $"SolidWorks ActivateDoc3 returned Error={activateError}.");
            }

            document.ClearSelection2(true);
            extension = document.Extension;
            var saveError = 0;
            var saveWarning = 0;
            var saveSucceeded = extension.SaveAs3(
                stepPath,
                (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                (int)swSaveAsOptions_e.swSaveAsOptions_Silent,
                null!,
                null!,
                ref saveError,
                ref saveWarning);
            if (!saveSucceeded || saveError != 0)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.ExportFailed,
                    $"SolidWorks SaveAs3 failed. Success={saveSucceeded}, Error={saveError}, Warning={saveWarning}.");
            }

            var artifact = StepArtifactInspector.Inspect(
                stepPath,
                saveError,
                saveWarning);
            return new PartSpikeReceipt(
                "linkfab-sw-part-spike-receipt.v1",
                "LF-P0-005",
                $"{plan.CaseId}-attempt-{attempt:000}",
                plan.CaseId,
                attempt,
                startedAt,
                DateTimeOffset.UtcNow,
                "SUCCEEDED",
                "COMPLETE",
                plan.ExpectedModelName,
                new SpikeSource(plan.SourceChecksum, workingCopyChecksum),
                new SpikeResolvedDocument(
                    "PART",
                    plan.Configuration,
                    []),
                writes,
                new SpikeRebuild(
                    "PASSED",
                    "EditRebuild3",
                    [],
                    []),
                [artifact],
                []);
        }
        catch (RunnerFailureException)
        {
            throw;
        }
        catch (System.Runtime.InteropServices.COMException exception)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.EquationWriteFailed,
                $"SolidWorks COM spike failed: 0x{exception.HResult:X8} {exception.Message}",
                exception);
        }
        finally
        {
            ComObject.Release(extension);
            ComObject.Release(equationManager);
            session?.Dispose();
        }
    }

}
