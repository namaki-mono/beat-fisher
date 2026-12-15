using System;
using BeatFisher.Content;

namespace BeatFisher.Fish
{
    /// <summary>
    /// A fish's natural weight, before its trait, the catch difficulty, the rod and the casting spot.
    /// Unity-free so balance sims can compile it. The numbers are in balance.json.
    /// </summary>
    internal static class FishWeight
    {
        private static FishWeightTuning T => Tuning.Current.FishWeight;

        /// <summary>
        /// Long, dense maps are heavier: 0.4 kg + 0.6 kg a minute + 0.001 kg a note, with notes = NPS × seconds of the
        /// hardest difficulty, capped at 10 minutes and 15 NPS. E.g. 3 minutes at 5 NPS is 3.1 kg.
        /// </summary>
        public static float Base(float durationSeconds, float nps, float seconds)
        {
            var t = T;
            float minutes = Math.Min(durationSeconds, t.MaxSeconds) / 60f;
            if (nps <= 0f || seconds <= 0f) return t.MinKg + t.KgPerMinuteNoNotes * minutes;
            return t.MinKg + t.KgPerMinute * minutes + t.KgPerNote * Math.Min(nps, t.MaxNps) * Math.Min(seconds, t.MaxSeconds);
        }

        /// <summary>Natural variation: most fish ×0.7–1.2, with a rare giant at ×1.6–2.5.</summary>
        public static float RollVariation(Random rng)
        {
            var t = T;
            bool giant = rng.NextDouble() < t.GiantChance;
            float min = giant ? t.GiantMin : t.NormalMin;
            float max = giant ? t.GiantMax : t.NormalMax;
            return min + (float)rng.NextDouble() * (max - min);
        }

        /// <summary>Whether a rolled variation is a giant's.</summary>
        public static bool IsGiant(float variation) => variation >= T.GiantMin;
    }
}
