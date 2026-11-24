using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Debugger.Common.OutputAssemblies;
using JetBrains.Application.changes;
using JetBrains.Application.FileSystemTracker;
using JetBrains.Application.Infra;
using JetBrains.Application.Parts;
using JetBrains.Application.Threading;
using JetBrains.DataFlow;
using JetBrains.Debugger.Host.Core.DebuggerOutputAssemblies;
using JetBrains.Lifetimes;
using JetBrains.Metadata.Reader.API;
using JetBrains.Metadata.Utils;
using JetBrains.ProjectModel;
using JetBrains.ReSharper.Plugins.Unity.Core.ProjectModel;
using JetBrains.ReSharper.Resources.Shell;
using JetBrains.Util;

#nullable enable

namespace JetBrains.ReSharper.Plugins.Unity.Rider.Integration.Debugger.Host.DebuggerOutputAssemblies
{
    // Unity sets up the C# projects to build to Temp\Bin\Debug, but doesn't use these at runtime. It compiles its own
    // versions to Library/ScriptAssemblies, optionally post-processing/IL rewriting, and loads them from here. This can
    // affect the debugger's "user code" handling - it can mark user code as external code. The debugger reads metadata
    // from assemblies in the project's output folder, and this is enough to recognise the assemblies that Unity
    // compiles and loads from another location (based on assembly name, version, culture, etc.)
    // But if the C# project has not been built, the debugger can't read the metadata and can only go by name. This
    // isn't enough to match the Unity assemblies, and they are marked as external code, and can be hidden in the stack
    // Note that this doesn't affect player debugging, as remote debugging doesn't seem to get the required assembly
    // details
    [SolutionComponent(Instantiation.DemandAnyThreadSafe)]
    public class UnityDebuggerOutputAssembliesProviderHost : IDebuggerOutputAssembliesProvider, IDebuggerOutputAssembliesTrackerContributor
    {
        public ISignal<IProject> Changed => myChanged;

        private readonly VirtualFileSystemPath myScriptAssembliesFolder;
        private readonly Lifetime myLifetime;
        private readonly IShellLocks myShellLocks;
        private readonly ISolution mySolution;
        private readonly UnitySolutionTracker myUnitySolutionTracker;
        private readonly ILogger myLogger;
        private readonly Signal<IProject> myChanged = new($"{nameof(UnityDebuggerOutputAssembliesProviderHost)}::{nameof(Changed)}");

        public UnityDebuggerOutputAssembliesProviderHost(Lifetime lifetime, IShellLocks shellLocks, ISolution solution,
            UnitySolutionTracker unitySolutionTracker, IFileSystemTracker fileSystemTracker, ILogger logger)
        {
            myLifetime = lifetime;
            myShellLocks = shellLocks;
            mySolution = solution;
            myUnitySolutionTracker = unitySolutionTracker;
            myLogger = logger;
            myScriptAssembliesFolder = solution.SolutionDirectory.Combine("Library/ScriptAssemblies");
            unitySolutionTracker.IsUnityProject.WhenTrueOnce(lifetime, _ =>
            {
                fileSystemTracker.AdviseDirectoryChanges(myLifetime, myScriptAssembliesFolder, false, OnScriptAssembliesFolderChanged);
                FireChangedForAllProjects();
            });
        }

        private void OnScriptAssembliesFolderChanged(FileSystemChangeDelta delta)
        {
            if (delta.ChangeType == FileSystemChangeType.CHANGED)
            {
                var changedFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var childDelta in delta.Children)
                {
                    if (childDelta.OldPath.IsNotEmpty) changedFileNames.Add(childDelta.OldPath.Name);
                    if (childDelta.NewPath.IsNotEmpty) changedFileNames.Add(childDelta.NewPath.Name);
                }
                FireChangedForChangedFiles(changedFileNames);
            }
            else
            {
                FireChangedForAllProjects();
            }
        }

        private void FireChangedForChangedFiles(HashSet<string> changedFileNames)
        {
            myShellLocks.ExecuteOrQueueReadLockEx(myLifetime, "FireUnityProjectOutputAssembliesChanged", () =>
            {
                foreach (var project in mySolution.GetAllProjects())
                {
                    if (!project.IsProjectFromUserView()) continue;
                    foreach (var targetFrameworkId in project.TargetFrameworkIds)
                    {
                        var outputAssemblyPath = project.GetOutputFilePath(targetFrameworkId).Name;
                        if (changedFileNames.Contains(outputAssemblyPath))
                        {
                            Changed.Fire(project);
                            break;
                        }
                    }
                }
            });
        }

        private void FireChangedForAllProjects()
        {
            myShellLocks.ExecuteOrQueueReadLockEx(myLifetime, "FireUnityProjectOutputAssembliesChanged", () =>
            {
                foreach (var project in mySolution.GetAllProjects())
                {
                    if (!project.IsProjectFromUserView()) continue;
                    Changed.Fire(project);
                }
            });
        }

        public IReadOnlyList<DebuggerOutputAssemblyInfo> GetProjectOutputAssemblies(IProject project)
        {
            if (!myUnitySolutionTracker.IsUnityProject.Value)
                return EmptyList<DebuggerOutputAssemblyInfo>.Instance;
            
            var assemblyInfoDatabase = mySolution.GetComponent<AssemblyInfoDatabase>();
            return GetOutputAssemblyInfosForProject(project, assemblyInfoDatabase).ToList();
        }

        public Task<IReadOnlyList<DebuggerOutputAssemblyInfo>> GetOutputAssembliesInfoAsync(Lifetime lifetime)
        {
            if (!myUnitySolutionTracker.IsUnityProject.Value)
            {
                return Task.FromResult<IReadOnlyList<DebuggerOutputAssemblyInfo>>(
                    EmptyList<DebuggerOutputAssemblyInfo>.Instance);
            }

            return lifetime.StartReadActionAsync(IReadOnlyList<DebuggerOutputAssemblyInfo> () =>
                GetOutputAssembliesInfoInternal().ToList());
        }

        private IEnumerable<DebuggerOutputAssemblyInfo> GetOutputAssembliesInfoInternal()
        {
            var assemblyInfoDatabase = mySolution.GetComponent<AssemblyInfoDatabase>();
            foreach (var project in mySolution.GetAllProjects())
            {
                if (!project.IsProjectFromUserView()) continue;
                foreach (var assemblyInfo in GetOutputAssemblyInfosForProject(project, assemblyInfoDatabase))
                    yield return assemblyInfo;
            }
        }

        private IEnumerable<DebuggerOutputAssemblyInfo> GetOutputAssemblyInfosForProject(IProject project, AssemblyInfoDatabase assemblyInfoDatabase)
        {
            var configurations = project.ProjectProperties.ActiveConfigurations;
            foreach (var targetFrameworkId in project.TargetFrameworkIds)
            {
                var pathMap = configurations.TryGetPathMap(targetFrameworkId);
                var outputAssemblyName = project.GetOutputFilePath(targetFrameworkId).Name;
                var projectLocation = project.ProjectFileLocation.Parent;
                var unityOutputPath = myScriptAssembliesFolder.Combine(outputAssemblyName);
                if (!unityOutputPath.IsEmpty && unityOutputPath.IsAbsolute)
                {
                    var (assemblyNameInfo, id) = assemblyInfoDatabase.GetAssemblyNameAndId(unityOutputPath.ToAssemblyLocation());
                        
                    if (assemblyNameInfo.IsNullOrEmpty())
                    {
                        // The file should always exist - Unity will make sure it's there, as long as there are no
                        // compile errors. And if there are compile errors (or the file doesn't exist for other
                        // reasons), then debugging is unlikely to be successful, so there's nothing useful we can
                        // do here
                        myLogger.Warn("Cannot create assembly name for {0}", unityOutputPath);
                        continue;
                    }

                    yield return new DebuggerOutputAssemblyInfo(
                        id.Mvid,
                        assemblyNameInfo, 
                        projectLocation.FullPath,
                        unityOutputPath.FullPath,
                        in pathMap);
                }
            }
        }
    }
}