using JetBrains.Annotations;
using JetBrains.Application.Parts;
using JetBrains.ProjectModel;
using JetBrains.ProjectModel.Assemblies.AssemblyToAssemblyResolvers;
using JetBrains.ProjectModel.Assemblies.Impl;
using JetBrains.ReSharper.Plugins.Unity.Core.ProjectModel;
using JetBrains.ReSharper.Plugins.Unity.Rider.Resources;
using JetBrains.ReSharper.UnitTestFramework.Execution.TestRunner;
using JetBrains.ReSharper.UnitTestFramework.Exploration.Artifacts;
using JetBrains.ReSharper.UnitTestFramework.Exploration.AttributeChecker;
using JetBrains.ReSharper.UnitTestProvider.nUnit.Common;
using JetBrains.ReSharper.UnitTestProvider.nUnit.v30;
using JetBrains.Util;
using JetBrains.Util.Dotnet.TargetFrameworkIds;

namespace JetBrains.ReSharper.Plugins.Unity.Rider.Integration.Core.Feature.UnitTesting;

[SolutionComponent(Instantiation.DemandAnyThreadSafe)]
public class UnityNUnitTestExplorerFromMetadata : NUnitTestExplorerFromMetadata
{
    private readonly UnitySolutionTracker myUnitySolutionTracker;

    public UnityNUnitTestExplorerFromMetadata(
        [NotNull] NUnitServiceProvider serviceProvider,
        [NotNull] IUnitTestAttributeChecker attributeChecker,
        [NotNull] AssemblyToAssemblyReferencesResolveManager resolveManager,
        [NotNull] ResolveContextManager resolveContextManager,
        [NotNull] UnitTestInstalledPackageChecker installedPackageChecker,
        [NotNull] INUnitTypeOrValuePresenterFactory presenterFactory,
        [NotNull] INUnitVersionDetector nUnitVersionDetector,
        [NotNull] UnitySolutionTracker unitySolutionTracker,
        [NotNull] ILogger logger)
        : base(serviceProvider, attributeChecker, resolveManager, resolveContextManager, installedPackageChecker,
            presenterFactory, nUnitVersionDetector, logger)
    {
        myUnitySolutionTracker = unitySolutionTracker;
    }

    public override PertinenceResult IsSupported(IProject project, TargetFrameworkId targetFrameworkId)
    {
        return myUnitySolutionTracker.IsUnityProject.Maybe.ValueOrDefault
            ? PertinenceResult.Yes
            : base.IsSupported(project, targetFrameworkId);
    }
}

[SolutionComponent(Instantiation.DemandAnyThreadSafe)]
public class UnityNUnitTestExplorerFromTestRunner : NUnitTestExplorerFromTestRunner
{
    private readonly UnitySolutionTracker myUnitySolutionTracker;

    public UnityNUnitTestExplorerFromTestRunner(
        [NotNull] NUnitTestProvider provider,
        [NotNull] ITestRunnerAgentManager agentManager,
        [NotNull] NUnitTestAdapter adapter,
        [NotNull] UnitTestInstalledPackageChecker installedPackageChecker,
        [NotNull] UnitySolutionTracker unitySolutionTracker)
        : base(provider, agentManager, adapter, installedPackageChecker)
    {
        myUnitySolutionTracker = unitySolutionTracker;
    }

    public override PertinenceResult IsSupported(IProject project, TargetFrameworkId targetFrameworkId)
    {
        return myUnitySolutionTracker.IsUnityProject.Maybe.ValueOrDefault
            ? PertinenceResult.Maybe(Strings.UnityTestsRequireMetadataDiscovery_Text)
            : base.IsSupported(project, targetFrameworkId);
    }
}
