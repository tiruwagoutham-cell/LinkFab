using System.Globalization;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace LinkFab.SwWorker.Runner;

internal static class SolidWorksAssemblySpike
{
    public static AssemblySpikeReceipt Execute(
        AssemblySpikeCasePlan plan,
        string workingPackageRoot,
        IReadOnlyList<AssemblyFileVerification> files,
        AssemblyComDiscoveryResult discovery,
        int attempt,
        DateTimeOffset startedAt)
    {
        SolidWorksSession? session = null;
        ConfigurationManager? configurationManager = null;
        Configuration? activeConfiguration = null;
        Component2? rootComponent = null;
        EquationMgr? rootEquationManager = null;
        ModelDocExtension? extension = null;

        try
        {
            session = SolidWorksSession.Start();
            var assemblyPath = ResolveInsideRoot(
                workingPackageRoot,
                plan.Assembly.RootAssemblyRelativePath);
            var openResult = session.OpenAssembly(
                assemblyPath,
                readOnly: false);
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
            var assembly = (AssemblyDoc)document;

            configurationManager = document.ConfigurationManager;
            activeConfiguration = configurationManager.ActiveConfiguration;
            var rootConfiguration = activeConfiguration.Name;
            if (ConfigurationActivation.RequiresSwitch(
                    rootConfiguration,
                    plan.Assembly.RootConfiguration) &&
                !document.ShowConfiguration2(
                    plan.Assembly.RootConfiguration))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.BindingInvalid,
                    $"SolidWorks could not activate root configuration '{plan.Assembly.RootConfiguration}'.");
            }
            if (ConfigurationActivation.RequiresSwitch(
                    rootConfiguration,
                    plan.Assembly.RootConfiguration))
            {
                ComObject.Release(activeConfiguration);
                activeConfiguration =
                    configurationManager.ActiveConfiguration;
                rootConfiguration = activeConfiguration.Name;
            }
            rootComponent = activeConfiguration.GetRootComponent3(false);
            if (rootComponent is null)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.AssemblyTraversalFailed,
                    "SolidWorks returned no root component for mutation.");
            }

            var writes = new List<AssemblyEquationWrite>();
            var modelMutations = new List<AssemblyModelMutation>();
            var rootTarget = plan.WriteTargets.Single(
                target => string.Equals(
                    target.Scope,
                    "ROOT_ASSEMBLY",
                    StringComparison.Ordinal));
            rootEquationManager = document.GetEquationMgr();
            var pendingRootWrites = ApplyWrites(
                rootEquationManager,
                rootTarget,
                plan.Inputs,
                plan.ReadbackTolerance);

            foreach (var target in plan.WriteTargets.Where(
                         target => string.Equals(
                             target.Scope,
                             "SHARED_SOURCE",
                             StringComparison.Ordinal)))
            {
                var mutation = ApplySharedSourceTarget(
                    assembly,
                    document,
                    rootComponent,
                    plan.Assembly.RootInstancePath,
                    target,
                    plan.Inputs,
                    plan.ReadbackTolerance,
                    workingPackageRoot,
                    writes);
                modelMutations.Add(mutation);
            }

            assembly.EditAssembly();
            if (!document.ForceRebuild3(false))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.RebuildFailed,
                    "SolidWorks ForceRebuild3(false) returned false for the root assembly.");
            }
            writes.AddRange(
                ReadBackWrites(
                    rootEquationManager,
                    pendingRootWrites,
                    plan.Inputs));

            var rootSaveError = 0;
            var rootSaveWarning = 0;
            var rootSaveSucceeded = document.Save3(
                (int)swSaveAsOptions_e.swSaveAsOptions_Silent,
                ref rootSaveError,
                ref rootSaveWarning);
            if (!rootSaveSucceeded || rootSaveError != 0)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.ExportFailed,
                    $"SolidWorks could not save the task-local assembly. Success={rootSaveSucceeded}, Error={rootSaveError}, Warning={rootSaveWarning}.");
            }
            modelMutations.Insert(
                0,
                new AssemblyModelMutation(
                    rootTarget.Scope,
                    rootTarget.SourceRelativePath,
                    rootTarget.ReferencedConfiguration,
                    rootTarget.InstancePaths,
                    rootTarget.Bindings
                        .Select(binding => binding.ParameterCode)
                        .ToArray(),
                    1,
                    "PASSED",
                    "SAVED",
                    rootSaveError,
                    rootSaveWarning));

            var artifactsDirectory = Path.Combine(
                workingPackageRoot,
                "..",
                "artifacts");
            artifactsDirectory = Path.GetFullPath(artifactsDirectory);
            if (!WorkDirectoryPolicy.IsWithinRoot(
                    Path.GetDirectoryName(workingPackageRoot)
                        ?? workingPackageRoot,
                    artifactsDirectory))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.UnsafePath,
                    "Assembly artifacts directory escaped the task directory.");
            }
            Directory.CreateDirectory(artifactsDirectory);
            var stepPath = Path.Combine(
                artifactsDirectory,
                $"{plan.ArtifactName}.step");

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
            var exportSucceeded = extension.SaveAs3(
                stepPath,
                (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                (int)swSaveAsOptions_e.swSaveAsOptions_Silent,
                null!,
                null!,
                ref saveError,
                ref saveWarning);
            if (!exportSucceeded || saveError != 0)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.ExportFailed,
                    $"SolidWorks assembly SaveAs3 failed. Success={exportSucceeded}, Error={saveError}, Warning={saveWarning}.");
            }
            var artifact = StepArtifactInspector.Inspect(
                stepPath,
                saveError,
                saveWarning);

            return new AssemblySpikeReceipt(
                "linkfab-sw-assembly-spike-receipt.v1",
                "LF-P0-007",
                $"{plan.CaseId}-attempt-{attempt:000}",
                plan.CaseId,
                attempt,
                startedAt,
                DateTimeOffset.UtcNow,
                "SUCCEEDED",
                "COMPLETE",
                session.Application.RevisionNumber(),
                rootConfiguration,
                plan.ArtifactName,
                plan.Inputs,
                files,
                new AssemblyExpectationComparison(
                    "PASSED",
                    discovery.Errors),
                discovery.Components.Count,
                discovery.SharedSources.Count,
                writes,
                modelMutations,
                new SpikeRebuild(
                    "PASSED",
                    "ForceRebuild3(false)",
                    [],
                    []),
                [artifact],
                []);
        }
        catch (RunnerFailureException)
        {
            throw;
        }
        catch (COMException exception)
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.EquationWriteFailed,
                $"SolidWorks assembly spike failed: 0x{exception.HResult:X8} {exception.Message}",
                exception);
        }
        finally
        {
            ComObject.Release(extension);
            ComObject.Release(rootEquationManager);
            ComObject.Release(rootComponent);
            ComObject.Release(activeConfiguration);
            ComObject.Release(configurationManager);
            session?.Dispose();
        }
    }

    private static AssemblyModelMutation ApplySharedSourceTarget(
        AssemblyDoc assembly,
        ModelDoc2 assemblyDocument,
        Component2 rootComponent,
        string rootInstancePath,
        AssemblyWriteTarget target,
        IReadOnlyDictionary<string, decimal> inputs,
        decimal tolerance,
        string workingPackageRoot,
        List<AssemblyEquationWrite> completedWrites)
    {
        Component2? component = null;
        ModelDoc2? componentModel = null;
        EquationMgr? equationManager = null;
        var editingComponent = false;

        try
        {
            component = FindComponent(
                rootComponent,
                rootInstancePath,
                target.InstancePaths[0]);
            if (component is null)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.AssemblyDependencyUnresolved,
                    $"Could not find shared source instance: {target.InstancePaths[0]}");
            }

            ValidateComponentTarget(
                component,
                target,
                workingPackageRoot);
            assemblyDocument.ClearSelection2(true);
            if (!component.Select4(false, null!, false))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.BindingInvalid,
                    $"SolidWorks could not select component '{target.InstancePaths[0]}'.");
            }

            var editInformation = 0;
            var editStatus = assembly.EditPart2(
                true,
                false,
                ref editInformation);
            if (editStatus !=
                (int)swEditPartCommandStatus_e.swEditPartSuccessful)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.BindingInvalid,
                    $"SolidWorks EditPart2 failed for '{target.InstancePaths[0]}'. Status={editStatus}, Information={editInformation}.");
            }
            editingComponent = true;

            componentModel = component.GetModelDoc2() as ModelDoc2;
            if (componentModel is null)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.AssemblyDependencyUnresolved,
                    $"SolidWorks returned no editable model for '{target.InstancePaths[0]}'.");
            }
            var activeConfiguration =
                SolidWorksPartDiscovery.ReadActiveConfiguration(componentModel);
            if (ConfigurationActivation.RequiresSwitch(
                    activeConfiguration,
                    target.ReferencedConfiguration) &&
                !componentModel.ShowConfiguration2(
                    target.ReferencedConfiguration))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.BindingInvalid,
                    $"SolidWorks could not activate '{target.ReferencedConfiguration}' for '{target.SourceRelativePath}'.");
            }

            equationManager = componentModel.GetEquationMgr();
            var pendingWrites = ApplyWrites(
                equationManager,
                target,
                inputs,
                tolerance);
            if (!componentModel.ForceRebuild3(false))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.RebuildFailed,
                    $"SolidWorks ForceRebuild3(false) returned false for '{target.SourceRelativePath}'.");
            }
            foreach (var write in ReadBackWrites(
                         equationManager,
                         pendingWrites,
                         inputs))
            {
                completedWrites.Add(write);
            }

            var saveError = 0;
            var saveWarning = 0;
            var saveSucceeded = componentModel.Save3(
                (int)swSaveAsOptions_e.swSaveAsOptions_Silent,
                ref saveError,
                ref saveWarning);
            if (!saveSucceeded || saveError != 0)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.ExportFailed,
                    $"SolidWorks could not save shared source '{target.SourceRelativePath}'. Success={saveSucceeded}, Error={saveError}, Warning={saveWarning}.");
            }

            return new AssemblyModelMutation(
                target.Scope,
                target.SourceRelativePath,
                target.ReferencedConfiguration,
                target.InstancePaths,
                target.Bindings
                    .Select(binding => binding.ParameterCode)
                    .ToArray(),
                1,
                "PASSED",
                "SAVED",
                saveError,
                saveWarning);
        }
        finally
        {
            ComObject.Release(equationManager);
            ComObject.Release(componentModel);
            if (editingComponent)
            {
                assembly.EditAssembly();
            }
            assemblyDocument.ClearSelection2(true);
            ComObject.Release(component);
        }
    }

    private static List<AssemblyEquationWrite> ApplyWrites(
        EquationMgr equationManager,
        AssemblyWriteTarget target,
        IReadOnlyDictionary<string, decimal> inputs,
        decimal tolerance)
    {
        var discovered = SolidWorksEquationReader.Read(equationManager);
        var requestedBindings = target.Bindings.ToDictionary(
            binding => binding.ParameterCode,
            binding => binding.EquationName,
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

        var writes = new List<AssemblyEquationWrite>(
            target.Bindings.Count);
        foreach (var binding in target.Bindings)
        {
            var equation = resolvedBindings[binding.ParameterCode];
            if (!equation.IsGlobalVariable)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.BindingInvalid,
                    $"Assembly binding '{binding.ParameterCode}' does not target a global variable.");
            }
            if (!inputs.TryGetValue(
                    binding.ParameterCode,
                    out var requestedValue))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.PackageInvalid,
                    $"Assembly case has no value for '{binding.ParameterCode}'.");
            }

            var beforeExpression =
                equationManager.Equation[equation.Index];
            var appliedExpression = EquationExpression.WithMillimeterValue(
                beforeExpression,
                requestedValue);
            equationManager.Equation[equation.Index] = appliedExpression;
            if (equationManager.Status != equation.Index)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.EquationWriteFailed,
                    $"SolidWorks rejected '{binding.ParameterCode}' at equation index {equation.Index} for '{target.SourceRelativePath}'.");
            }

            writes.Add(
                new AssemblyEquationWrite(
                    $"write-{target.Scope.ToLowerInvariant()}-{Path.GetFileNameWithoutExtension(target.SourceRelativePath).ToLowerInvariant()}-{binding.ParameterCode.ToLowerInvariant()}",
                    binding.ParameterCode,
                    target.Scope,
                    target.SourceRelativePath,
                    target.ReferencedConfiguration,
                    binding.EquationName,
                    requestedValue,
                    0,
                    "mm",
                    tolerance,
                    equation.Index,
                    beforeExpression,
                    appliedExpression,
                    string.Empty,
                    "PENDING_READBACK"));
        }
        return writes;
    }

    private static List<AssemblyEquationWrite> ReadBackWrites(
        EquationMgr equationManager,
        List<AssemblyEquationWrite> writes,
        IReadOnlyDictionary<string, decimal> inputs)
    {
        var completed = new List<AssemblyEquationWrite>(writes.Count);
        foreach (var write in writes)
        {
            var readbackExpression =
                equationManager.Equation[write.EquationIndex];
            var readbackValue = Convert.ToDecimal(
                equationManager.Value[write.EquationIndex],
                CultureInfo.InvariantCulture);
            if (equationManager.Status != write.EquationIndex)
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.ReadbackMismatch,
                    $"SolidWorks could not read equation index {write.EquationIndex} for '{write.SourceRelativePath}'.");
            }
            var expectedValue = inputs[write.ParameterCode];
            if (!ReadbackValidation.IsWithinTolerance(
                    expectedValue,
                    readbackValue,
                    write.Tolerance))
            {
                throw new RunnerFailureException(
                    RunnerErrorCodes.ReadbackMismatch,
                    $"{write.ParameterCode} expected {expectedValue}mm but read back {readbackValue}mm from '{write.SourceRelativePath}'.");
            }

            completed.Add(
                write with
                {
                    ReadbackValue = readbackValue,
                    ReadbackExpression = readbackExpression,
                    Status = "APPLIED",
                });
        }
        return completed;
    }

    private static Component2? FindComponent(
        Component2 parent,
        string parentInstancePath,
        string targetInstancePath)
    {
        var childrenValue = parent.GetChildren();
        if (childrenValue is not Array children)
        {
            return null;
        }

        foreach (var childValue in children)
        {
            if (childValue is not Component2 child)
            {
                continue;
            }

            var childPath =
                $"{parentInstancePath}/{GetDisplayName(child.Name2)}";
            if (string.Equals(
                    childPath,
                    targetInstancePath,
                    StringComparison.Ordinal))
            {
                return child;
            }

            var nested = FindComponent(
                child,
                childPath,
                targetInstancePath);
            ComObject.Release(child);
            if (nested is not null)
            {
                return nested;
            }
        }
        return null;
    }

    private static void ValidateComponentTarget(
        Component2 component,
        AssemblyWriteTarget target,
        string workingPackageRoot)
    {
        var sourcePath = Path.GetFullPath(component.GetPathName());
        if (!WorkDirectoryPolicy.IsWithinRoot(
                workingPackageRoot,
                sourcePath))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.AssemblyDependencyUnresolved,
                $"Shared source resolved outside the task package: {sourcePath}");
        }
        var sourceRelativePath = Path.GetRelativePath(
                workingPackageRoot,
                sourcePath)
            .Replace('\\', '/');
        if (!string.Equals(
                sourceRelativePath,
                target.SourceRelativePath.Replace('\\', '/'),
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(
                component.ReferencedConfiguration,
                target.ReferencedConfiguration,
                StringComparison.Ordinal))
        {
            throw new RunnerFailureException(
                RunnerErrorCodes.AssemblyExpectationMismatch,
                $"Shared source target drifted: expected={target.SourceRelativePath}|{target.ReferencedConfiguration}:actual={sourceRelativePath}|{component.ReferencedConfiguration}");
        }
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
}
