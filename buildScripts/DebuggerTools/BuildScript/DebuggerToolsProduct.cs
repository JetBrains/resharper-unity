using JetBrains.Application.BuildScript.Compile;
using JetBrains.Application.BuildScript.Solution;
using JetBrains.Build;
using JetBrains.Rider.Backend.BuildScript;
using JetBrains.Util;

namespace JetBrains.ReSharper.Plugins.Unity.DebuggerTools.BuildScript;

public class DebuggerToolsProduct
{
    public static readonly SubplatformName SubplatformName = new((RelativePath)"Plugins" / "ReSharperUnity" / "buildScripts" / "DebuggerTools");

    public static readonly RelativePath DebuggerToolsFolder = RiderLocations.PluginsFolder / "rider-unity" / "DotFiles";

    public const string ProductTechnicalName = "Unity.DebuggerTools";

    [BuildStep]
    public static SubplatformComponentForPackagingFast[] ProductMetaDependency(AllAssembliesOnSources allassSrc) =>
      RiderProductComponents.CreateIfOnSources(allassSrc, SubplatformName);
}
