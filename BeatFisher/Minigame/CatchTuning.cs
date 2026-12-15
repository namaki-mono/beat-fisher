using BeatFisher.Content;

namespace BeatFisher.Minigame
{
    public enum CatchDifficulty
    {
        Easy,
        Normal,
        Hard,
        Expert
    }

    /// <summary>Per-difficulty knobs for the catch minigame, from balance.json. Hard is the original tuning.</summary>
    internal readonly struct CatchTuning
    {
        /// <summary>Multiplies the fish's own difficulty (how lively it is).</summary>
        public readonly float FishScale;
        /// <summary>Catch zone height as a fraction of the track.</summary>
        public readonly float ZoneSize;
        /// <summary>Multiplies how fast progress drains while the fish is outside the zone.</summary>
        public readonly float LossScale;
        /// <summary>Multiplies fish weight: harder settings land bigger fish (and so more XP).</summary>
        public readonly float WeightScale;

        private CatchTuning(DifficultyTuning t)
        {
            FishScale = t.FishScale;
            ZoneSize = t.ZoneSize;
            LossScale = t.LossScale;
            WeightScale = t.WeightScale;
        }

        public static CatchTuning For(CatchDifficulty difficulty)
        {
            var table = Tuning.Current.Difficulty;
            switch (difficulty)
            {
                case CatchDifficulty.Easy: return new CatchTuning(table.Easy);
                case CatchDifficulty.Normal: return new CatchTuning(table.Normal);
                case CatchDifficulty.Expert: return new CatchTuning(table.Expert);
                default: return new CatchTuning(table.Hard);
            }
        }
    }
}
