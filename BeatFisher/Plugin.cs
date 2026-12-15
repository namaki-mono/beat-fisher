using BeatFisher.Configuration;
using BeatFisher.Core;
using BeatFisher.Installers;
using BeatFisher.Patches;
using IPA;
using IPA.Config.Stores;
using IPA.Loader;
using SiraUtil.Zenject;
using IPALogger = IPA.Logging.Logger;

namespace BeatFisher
{
    [Plugin(RuntimeOptions.SingleStartInit), NoEnableDisable]
    public class Plugin
    {
        internal static IPALogger Log { get; private set; }
        internal static PluginMetadata Metadata { get; private set; }

        [Init]
        public Plugin(IPALogger logger, IPA.Config.Config config, PluginMetadata metadata, Zenjector zenjector)
        {
            Log = logger;
            Metadata = metadata;
            PluginConfig.Instance = config.Generated<PluginConfig>();
            LocalizationSheetPatch.Apply();
            Log.Info(ContentOverrides.Reload());

            zenjector.UseLogger(logger);
            zenjector.Install<MenuInstaller>(Location.Menu);

            Log.Info($"{metadata.Name} {metadata.HVersion} initialized.");
        }
    }
}
