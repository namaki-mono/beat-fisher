using BeatFisher.BeatSaver;
using BeatFisher.Configuration;
using BeatFisher.Core;
using BeatFisher.Core.Fishing;
using BeatFisher.Data;
using BeatFisher.Feedback;
using BeatFisher.Input;
using BeatFisher.Maps;
using BeatFisher.Patches;
using BeatFisher.UI;
using Zenject;

namespace BeatFisher.Installers
{
    internal class MenuInstaller : Installer
    {
        public override void InstallBindings()
        {
            Container.BindInstance(PluginConfig.Instance).AsSingle();
            Container.Bind<ModeRules>().AsSingle();
            Container.Bind<Unlocks>().AsSingle();
            Container.Bind<DevCheats>().AsSingle();
            Container.Bind<Loadout>().AsSingle();
            Container.Bind<CosmeticPrefs>().AsSingle();

            Container.BindInterfacesAndSelfTo<HandInput>().AsSingle();
            Container.BindInterfacesAndSelfTo<FishingWorld>().AsSingle();
            Container.Bind<FishingContext>().AsSingle();
            Container.Bind<FishingTelemetry>().AsSingle();
            Container.Bind<FishingDebug>().AsSingle();
            Container.Bind<RodLoad>().AsSingle();
            Container.Bind<CastController>().AsSingle();
            Container.Bind<BiteController>().AsSingle();
            Container.Bind<FightController>().AsSingle();
            Container.BindInterfacesAndSelfTo<CatchResolver>().AsSingle();
            Container.BindInterfacesAndSelfTo<FishingSession>().AsSingle();
            Container.BindInterfacesAndSelfTo<Haptics>().AsSingle();
            Container.BindInterfacesAndSelfTo<Sfx>().AsSingle();
            Container.Bind<BeatSaverClient>().AsSingle();
            Container.BindInterfacesAndSelfTo<MapPrefetcher>().AsSingle();
            Container.Bind<MapDownloader>().AsSingle();
            Container.Bind<OwnedMaps>().AsSingle();
            Container.Bind<CaughtPlaylist>().AsSingle();
            Container.Bind<LevelNavigator>().AsSingle();
            Container.BindInterfacesAndSelfTo<PreviewAudio>().AsSingle();
            Container.BindInterfacesAndSelfTo<CatchHistory>().AsSingle();
            Container.BindInterfacesAndSelfTo<MilestoneTracker>().AsSingle();
            Container.BindInterfacesAndSelfTo<Angler>().AsSingle();
            Container.BindInterfacesAndSelfTo<AnglerFeedback>().AsSingle();
            Container.BindInterfacesTo<LevelFinishedPatch>().AsSingle();
            Container.BindInterfacesAndSelfTo<CatchPanel>().AsSingle();
            Container.BindInterfacesAndSelfTo<TackleBox>().AsSingle();
            Container.BindInterfacesAndSelfTo<RodRack>().AsSingle();
            Container.BindInterfacesAndSelfTo<TrophyPanel>().AsSingle();
            Container.BindInterfacesAndSelfTo<DockDecor>().AsSingle();
            Container.BindInterfacesAndSelfTo<CosmeticDresser>().AsSingle();
            Container.BindInterfacesTo<PondLayout>().AsSingle();

            // Menu UI: "BeatFisher" (settings) mod button, fishing mode
            Container.BindInterfacesAndSelfTo<FishingMode>().AsSingle();
            Container.BindInterfacesTo<MenuIntegration>().AsSingle();
            Container.BindInterfacesTo<VRPointerPatch>().AsSingle();

            // The world must exist before anything that uses its objects initializes
            Container.BindExecutionOrder<FishingWorld>(-100);
            // Angler progress is seeded from the history on first run
            Container.BindExecutionOrder<CatchHistory>(-90);
            Container.BindExecutionOrder<MilestoneTracker>(-85);
            Container.BindExecutionOrder<Angler>(-80);
        }
    }
}
