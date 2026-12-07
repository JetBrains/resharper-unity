using JetBrains.Application.BuildScript.Compile;
using JetBrains.Application.BuildScript.Solution;
using JetBrains.Build;
using JetBrains.Rider.Backend.BuildScript;
using JetBrains.Util;

namespace JetBrains.ReSharper.Plugins.Unity.Rider.BuildScript
{
  /// <summary>
  ///   Defines a bundled plugin which drives adding the referenced packages as a plugin for Rider.
  /// </summary>
  public class UnityInRiderProduct
  {
    public static readonly SubplatformName ThisSubplatformName = new((RelativePath)"Plugins" / "ReSharperUnity" / "resharper" / "resharper-unity" / "src" / "Unity.Rider");

    public static readonly RelativePath PluginFolder = RiderLocations.PluginsFolder / "rider-unity";

    public const string ProductTechnicalName = "Unity";

    public const string PluginId = "com.intellij.resharper.unity";

    [BuildStep]
    public static SubplatformComponentForPackagingFast[] ProductMetaDependency(AllAssembliesOnSources allassSrc) =>
      RiderProductComponents.CreateIfOnSources(allassSrc, ThisSubplatformName);
  }
    
  // Do not move to debugger worker due to dependencies
  public class UnityDebuggerProduct
  {
      public static readonly SubplatformName SubplatformName = new((RelativePath)"Plugins" / "ReSharperUnity" / "debugger" / "debugger-worker");

      public static readonly RelativePath DebuggerFolder = UnityInRiderProduct.PluginFolder / "dotnetDebuggerWorker";

      public const string ProductTechnicalName = "Unity.Debugger";

      [BuildStep]
      public static SubplatformComponentForPackagingFast[] ProductMetaDependency(AllAssembliesOnSources allassSrc) =>
        RiderProductComponents.CreateIfOnSources(allassSrc, SubplatformName);
  }
}