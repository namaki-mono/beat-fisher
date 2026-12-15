using System.Linq;
using System.Threading.Tasks;

namespace BeatFisher.Maps
{
    /// <summary>Opens Solo with a level selected in the Custom Songs category.</summary>
    internal class LevelNavigator
    {
        private MainFlowCoordinator _mainFlowCoordinator;

        public LevelNavigator([Zenject.InjectOptional] MainFlowCoordinator mainFlowCoordinator)
        {
            _mainFlowCoordinator = mainFlowCoordinator;
        }

        private MainFlowCoordinator MainFlow =>
            _mainFlowCoordinator != null ? _mainFlowCoordinator : (_mainFlowCoordinator = BeatSaberMarkupLanguage.BeatSaberUI.MainFlowCoordinator);

        public void OpenInSolo(BeatmapLevel level)
        {
            var pack = (BeatmapLevelPack)SongCore.Loader.CustomLevelsPack;

            // Prefer Standard, at its hardest difficulty
            var keys = level.GetBeatmapKeys().ToList();
            var standard = keys.Where(k => k.beatmapCharacteristic.serializedName == "Standard").ToList();
            var key = (standard.Count > 0 ? standard : keys).OrderByDescending(k => k.difficulty).FirstOrDefault();

            // The game's own SelectLevelDestination leaves the level category unset, which opens the song list
            // on its default view with nothing selected. Set the start state with the Custom Songs category ourselves,
            // then let the game dismiss any open sub-menus and present Solo.
            var solo = MainFlow._soloFreePlayFlowCoordinator;
            var state = new LevelSelectionFlowCoordinator.State(SelectLevelCategoryViewController.LevelCategory.CustomSongs, pack, in key, level);
            solo.Setup(state);
            MainFlow.ProcessMenuDestinationRequest(new SelectSubMenuDestination(SelectSubMenuDestination.Destination.SoloFreePlay));
            EnsureSelected(solo, pack, level);
        }

        /// <summary>
        /// Safety net: the start state doesn't always take (seen on the first catch of a session), so once Solo is up,
        /// check the level really is selected and select it directly if not.
        /// </summary>
        private static async void EnsureSelected(SoloFreePlayFlowCoordinator solo, BeatmapLevelPack pack, BeatmapLevel level)
        {
            const int checks = 16;
            const int maxSelects = 2;   // each select restarts the song preview, so don't keep hammering it
            bool packRequested = false;
            int selects = 0;
            for (int i = 0; i < checks; i++)
            {
                await Task.Delay(250);
                var nav = solo.levelSelectionNavigationController;
                if (nav == null || !nav.isActivated) continue;

                // Compare by id: SongCore can hand out a different BeatmapLevel object for the same map
                if (nav.beatmapLevel?.levelID == level.levelID)
                {
                    if (i > 0) Plugin.Log.Info($"Caught map selected in Solo after {i + 1} checks.");
                    return;
                }

                if (nav.selectedBeatmapLevelPack?.packID != pack.packID && !packRequested)
                {
                    Plugin.Log.Info($"Solo opened on '{nav.selectedBeatmapLevelPack?.packName}' ({nav.selectedLevelCategory}); switching to the custom levels pack.");
                    nav._levelFilteringNavigationController.SelectAnnotatedBeatmapLevelCollection(pack);
                    packRequested = true;
                    continue;
                }

                if (selects >= maxSelects) break;
                selects++;
                Plugin.Log.Info($"Caught map wasn't selected in Solo (showing '{nav.beatmapLevel?.songName}' {nav.beatmapLevel?.levelID}, want {level.levelID}); selecting it.");
                nav._levelCollectionNavigationController.SelectLevel(level);
            }
            Plugin.Log.Warn("Couldn't confirm the caught map is selected in Solo.");
        }
    }
}
