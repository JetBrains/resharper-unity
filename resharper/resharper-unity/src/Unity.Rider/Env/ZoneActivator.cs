using JetBrains.Application.BuildScript.Application.Zones;
using JetBrains.Application.Environment;
using JetBrains.ReSharper.Plugins.Unity.Rider.BuildScript;
using JetBrains.Rider.Backend.Env;
using JetBrains.Rider.Backend.Product;

namespace JetBrains.ReSharper.Plugins.Unity.Rider.Env
{
    [ZoneMarker, ZoneActivator]
    public class ZoneActivator(RiderPluginManager riderPluginManager)
        : RiderPluginZoneActivator(riderPluginManager, UnityInRiderProduct.PluginId),
            IRequire<IRiderProductEnvironmentZone>,
            IActivateDynamic<IRiderUnityPluginZone>,
            IActivateDynamic<IUnityShaderZone>;
}
