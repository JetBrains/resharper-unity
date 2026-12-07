using JetBrains.Application.BuildScript.Application.Zones;
using JetBrains.Application.Environment;
using JetBrains.ReSharper.Plugins.Json;
using JetBrains.ReSharper.Plugins.Yaml;
using JetBrains.ReSharper.Plugins.Unity.Rider.BuildScript;
using JetBrains.Rider.Backend.Env;

namespace JetBrains.ReSharper.Plugins.Unity.Rider.Env
{
    [ZoneMarker, ZoneActivator]
    public class LanguageZonesDeactivator(RiderPluginManager riderPluginManager)
        : RiderPluginZoneActivator(riderPluginManager, UnityInRiderProduct.PluginId),
            IRequire<IRiderBackendSharedFeatureEnvironmentZone>,
            IDeactivateDynamic<ILanguageJsonNewZone>,
            IDeactivateDynamic<ILanguageYamlZone>;
}
