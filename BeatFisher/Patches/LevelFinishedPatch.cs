using BeatFisher.Data;
using SiraUtil.Affinity;

namespace BeatFisher.Patches
{
    /// <summary>
    /// Watches for solo levels finishing so clearing a map you caught pays the angler bonus.
    /// MenuTransitionsHelper lives in the menu scene, which stays loaded (just inactive) during gameplay.
    /// </summary>
    internal class LevelFinishedPatch : IAffinity
    {
        private const string CustomLevelPrefix = "custom_level_";

        private readonly Angler _angler;

        public LevelFinishedPatch(Angler angler)
        {
            _angler = angler;
        }

        [AffinityPostfix]
        [AffinityPatch(typeof(MenuTransitionsHelper), nameof(MenuTransitionsHelper.HandleMainGameSceneDidFinish))]
        private void Postfix(StandardLevelScenesTransitionSetupDataSO standardLevelScenesTransitionSetupData, LevelCompletionResults levelCompletionResults)
        {
            if (levelCompletionResults.levelEndStateType != LevelCompletionResults.LevelEndStateType.Cleared) return;
            if (standardLevelScenesTransitionSetupData.practiceSettings != null) return;

            // Custom levels are "custom_level_<40 hex hash>", sometimes with a suffix for duplicates
            var level = standardLevelScenesTransitionSetupData.beatmapLevel;
            string id = level?.levelID;
            if (id == null || !id.StartsWith(CustomLevelPrefix) || id.Length < CustomLevelPrefix.Length + 40) return;

            // How hard the played difficulty is (notes per second) and how well it went (score share of the max)
            var key = standardLevelScenesTransitionSetupData.beatmapKey;
            var data = standardLevelScenesTransitionSetupData.transformedBeatmapData;
            var basic = level.GetDifficultyBeatmapData(key.beatmapCharacteristic, key.difficulty);
            int notes = data?.cuttableNotesCount ?? basic?.notesCount ?? 0;
            int maxScore = data != null ? ScoreModel.ComputeMaxMultipliedScoreForBeatmap(data)
                : basic != null ? ScoreModel.ComputeQuickInaccurateMaxMultipliedScoreForBeatmap(basic) : 0;
            float nps = level.songDuration > 0f ? notes / level.songDuration : 0f;
            float scoreShare = maxScore > 0 ? (float)levelCompletionResults.modifiedScore / maxScore : 0f;

            _angler.OnLevelCleared(id.Substring(CustomLevelPrefix.Length, 40), nps, scoreShare, levelCompletionResults.fullCombo);
        }
    }
}
