using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using JetBrains.Application.platforms;
using JetBrains.ProjectModel;
using JetBrains.ProjectModel.Properties;
using JetBrains.ProjectModel.Propoerties;
using JetBrains.ReSharper.Plugins.Unity.Core.ProjectModel.Properties.Flavours;
using JetBrains.ReSharper.TestFramework;
using JetBrains.TestFramework;
using JetBrains.TestFramework.Projects;
using JetBrains.Util;
using JetBrains.Util.Dotnet.TargetFrameworkIds;
using NuGet.Packaging.Core;

namespace JetBrains.ReSharper.Plugins.Tests.Unity
{
    // ReSharper disable InconsistentNaming
    public enum UnityVersion
    {
        Unity54,
        Unity55,
        Unity56,
        Unity2017_1,
        Unity2017_2,
        Unity2017_3,
        Unity2017_4,
        Unity2018_1,
        Unity2018_2,
        Unity2018_3,
        Unity2018_4,
        Unity2019_1,
        Unity2019_2,
        Unity2019_3,
        Unity2019_4,
        Unity2020_1,
        Unity2022_3,
        Unity6000_6,
        Unity7000_0,

        // General rule: Keep the default version at the latest LTS Unity version
        // If you need a newer/specific version for a specific test, use [TestUnity(UnityVersion.Unity2020_1)], etc.
        DefaultTestVersion = Unity2019_4
    }
    // ReSharper restore InconsistentNaming

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class TestUnityAttribute : TestAspectAttribute,
        ITestPackagesProvider,
        ITestFlavoursProvider,
        ITestTargetFrameworkIdProvider,
        ITestFileExtensionProvider,
        ICustomProjectPropertyAttribute,
        IReuseSolutionScopeAttribute,
        ITestDataPackagesProvider
    {
        private static readonly Version ourDefaultVersion = ToVersion(UnityVersion.DefaultTestVersion);
        private static readonly Version ourMinNetworkingVersion = new(5, 5);
        private static readonly Version ourMaxNetworkingVersion = new(2018, 4, int.MaxValue);

        // TestDataLibs packages are only published up to 2022.3. Newer Unity versions reuse the newest
        // available package - we only need the API surface (MonoBehaviour, SerializeField) to resolve, not
        // the exact revision. The Unity version the plugin sees comes from DefineConstants, not from here.
        private static readonly Version ourMaxTestDataLibsVersion = new(2022, 3);

        private readonly Version myVersion;

        public TestUnityAttribute() : this(ourDefaultVersion) { }

        public TestUnityAttribute(UnityVersion version) : this(ToVersion(version)) { }
        public TestUnityAttribute(int major, int minor) : this(new Version(major, minor)) { }
        public TestUnityAttribute(int major, int minor, int build) : this(new Version(major, minor, build)) { }

        private TestUnityAttribute(Version version)
        {
            myVersion = version;
        }

        public bool IncludeNetworking { get; set; }

        public TargetFrameworkId GetTargetFrameworkId()
        {
            return TargetFrameworkId.Create(FrameworkIdentifier.NetFramework, new Version(4, 0));
        }

        IEnumerable<PackageDependency> ITestPackagesProvider.GetPackages(TargetFrameworkId? targetFrameworkId)
        {
            // unlisted on nuget.org
            return from name in GetPackageNames()
                select TestPackagesAttribute.ParsePackageDependency(name);
        }

        IEnumerable<PackageDependency> ITestDataPackagesProvider.GetPackages(TargetFrameworkId? targetFrameworkId)
        {
            return TestPlatformAttribute.GetCompatiblePackages(GetTargetFrameworkId());
        }

        private IEnumerable<string> GetPackageNames()
        {
            var version = ToVersionString(myVersion);
            yield return $"JetBrains.Resharper.Unity.TestDataLibs/{version}";
            if (IncludeNetworking)
            {
                if (myVersion < ourMinNetworkingVersion)
                    throw new InvalidOperationException("Network libs not available for Unity 5.4");
                if (myVersion > ourMaxNetworkingVersion)
                    throw new InvalidOperationException("Network libs no longer supported in Unity 2019.1+");
                yield return $"JetBrains.Resharper.Unity.TestDataLibs.Networking/{version}";
            }
        }

        public Guid[] GetProjectTypeGuids()
        {
            return new[] {UnityProjectFlavor.UnityProjectFlavorGuid};
        }

        bool ITestTargetFrameworkIdProvider.Inherits => false;

        bool ITestFlavoursProvider.Inherits => false;

        bool ITestPackagesProvider.Inherits => false;

        bool ITestDataPackagesProvider.Inherits => false;

        public string Extension => CSharpProjectFileType.CS_EXTENSION;

        public string DefineConstants
        {
            get
            {
                var sb = new StringBuilder();
                sb.Append($"UNITY_{myVersion.Major};UNITY_{myVersion.Major}_{myVersion.Minor}");
                if (myVersion.Build >= 0)
                    sb.Append($";UNITY_{myVersion.Major}_{myVersion.Minor}_{myVersion.Build}");
                return sb.ToString();
            }
        }

        private static Version ToVersion(UnityVersion version)
        {
            return version switch
            {
                UnityVersion.Unity54 => new Version(5, 4),
                UnityVersion.Unity55 => new Version(5, 5),
                UnityVersion.Unity56 => new Version(5, 6),
                UnityVersion.Unity2017_1 => new Version(2017, 1, 0),
                UnityVersion.Unity2017_2 => new Version(2017, 2, 0),
                UnityVersion.Unity2017_3 => new Version(2017, 3, 0),
                UnityVersion.Unity2017_4 => new Version(2017, 4, 0),
                UnityVersion.Unity2018_1 => new Version(2018, 1, 0),
                UnityVersion.Unity2018_2 => new Version(2018, 2, 0),
                UnityVersion.Unity2018_3 => new Version(2018, 3, 0),
                UnityVersion.Unity2018_4 => new Version(2018, 4, 0),
                UnityVersion.Unity2019_1 => new Version(2019, 1, 0),
                UnityVersion.Unity2019_2 => new Version(2019, 2, 0),
                UnityVersion.Unity2019_3 => new Version(2019, 3, 0),
                UnityVersion.Unity2019_4 => new Version(2019, 4, 0),
                UnityVersion.Unity2020_1 => new Version(2020, 1, 0),
                UnityVersion.Unity2022_3 => new Version(2022, 3, 0),
                UnityVersion.Unity6000_6 => new Version(6000, 6, 0),
                UnityVersion.Unity7000_0 => new Version(7000, 0, 0),
                _ => throw new ArgumentOutOfRangeException(nameof(version), version, null)
            };
        }

        private static string ToVersionString(Version version)
        {
            // Note that the .0 here doesn't mean e.g. Unity 2018.1.0f1, it's just the package number. The actual
            // revision used is irrelevant, as we're interested in resolving the API, not in minor fixes
            if (version > ourMaxTestDataLibsVersion)
                version = ourMaxTestDataLibsVersion;
            return $"{version.Major}.{version.Minor}.0";
        }

        public string PropertyName => "DefineConstants";
        public string PropertyValue => DefineConstants;

        protected override void OnBeforeTestExecute(TestAspectContext context)
        {
            foreach (var activeConfiguration in context.TestProject.ProjectProperties
                .GetActiveConfigurations<CSharpProjectConfiguration>())
            {
                var projectConfiguration = activeConfiguration;
                var oldCompilationSymbols = projectConfiguration.DefineConstants;
                if (string.IsNullOrEmpty(projectConfiguration.DefineConstants))
                    projectConfiguration.DefineConstants = DefineConstants;
                else
                {
                    // Remove any UNITY_ version defines already in there. This might happen if the attribute has been
                    // applied to a class, and then also to a method to override.
                    projectConfiguration.DefineConstants = string.Join(";",
                        projectConfiguration.DefineConstants.Split(';').Where(s => !s.StartsWith("UNITY_"))
                            .Concat(DefineConstants));
                }

                context.TestLifetime.OnTermination(() => projectConfiguration.DefineConstants = oldCompilationSymbols);
            }
        }

        // If we're not using the same test version, make sure we clean out the old Unity references. Because all
        // versions have an assembly version of 0.0, the test framework doesn't see that they're different, and they'll
        // get reused when they shouldn't
        string IReuseSolutionScopeAttribute.ScopeName => myVersion.ToString();
    }
}