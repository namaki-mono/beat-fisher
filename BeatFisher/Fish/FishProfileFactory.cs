using System;
using System.Linq;
using BeatFisher.BeatSaver;
using BeatFisher.Content;

namespace BeatFisher.Fish
{
    /// <summary>
    /// Turns what we know about a catch into fish behavior. The single place to change
    /// how difficulty works (map stats, progression, rods, baits...).
    /// </summary>
    internal static class FishProfileFactory
    {
        /// <summary>A random fish (used when no map is attached).</summary>
        public static FishProfile Random(Random rng)
        {
            var motions = (FishMotion[])Enum.GetValues(typeof(FishMotion));
            return new FishProfile
            {
                Difficulty = 0.15f + (float)rng.NextDouble() * 0.7f,
                Motion = motions[rng.Next(motions.Length)],
                WeightKg = 0.5f + (float)rng.NextDouble() * 4f,
            };
        }

        /// <summary>
        /// A fish shaped by its map: harder maps (higher NPS, Expert+, longer) fight harder, the species family
        /// (or BPM, for Wild) picks the motion style, song length and note count set the weight, and it may roll a trait.
        /// </summary>
        public static FishProfile FromMap(MapDetail map, MapVersion version, Random rng)
        {
            var t = Tuning.Current.FishProfile;
            var standard = version.StandardDiffs();

            float maxNps = Species.MaxNps(version);
            bool hasExpertPlus = standard.Any(d => d.Difficulty == "ExpertPlus");
            float duration = map.Metadata?.Duration ?? 180;

            // The hardest difficulty (the one with the most notes per second) sets the weight and, by its NJS, the catch zone
            var hardest = standard.OrderByDescending(d => d.Nps).ThenByDescending(d => d.Njs).FirstOrDefault();

            float length = InverseLerp(t.ShortestSeconds, t.LongestSeconds, duration);
            // Without note counts (an installed map), the length stands in for them, as it does for the weight
            float density = hardest?.Nps <= 0f ? length : InverseLerp(t.NpsEasiest, t.NpsHardest, maxNps);
            float difficulty = density * t.NpsShare + (hasExpertPlus ? t.ExpertPlusBonus : 0f) + length * t.LengthShare;

            // Size: longer, denser maps are bigger fish, with some natural variation
            float variation = FishWeight.RollVariation(rng);
            float weight = FishWeight.Base(duration, hardest?.Nps ?? 0f, hardest?.Seconds ?? 0f) * variation;

            var family = Species.Classify(map, version).Family;
            float bpm = map.Metadata?.Bpm ?? 120f;
            var profile = new FishProfile
            {
                Difficulty = Clamp(difficulty, t.MinDifficulty, 1f),
                Motion = family.Motion ?? MotionForBpm(bpm, rng),
                WeightKg = (float)Math.Round(weight, 1),
                Giant = FishWeight.IsGiant(variation),
                ZoneScale = ZoneScaleForNjs(hardest?.Njs ?? 0f),
            };
            FishTraits.Apply(profile, FishTraits.Roll(family, rng));
            return profile;
        }

        /// <summary>
        /// The catch zone for a map's note jump speed: 16 is neutral, faster maps shrink the zone and slower ones grow it,
        /// more steeply the further from 16 (NJS 20 ×0.92, 24 ×0.79, 26+ ×0.7; 12 ×1.08, 6 or less ×1.3). An unknown NJS is neutral.
        /// </summary>
        public static float ZoneScaleForNjs(float njs)
        {
            if (njs <= 0f) return 1f;
            var t = Tuning.Current.FishProfile;
            float offset = njs - t.NeutralNjs;
            float change = Math.Min(t.MaxZoneChange, t.MaxZoneChange * (float)Math.Pow(Math.Abs(offset) / t.ZoneChangeRange, t.ZoneChangePower));
            return 1f - Math.Sign(offset) * change;
        }

        /// <summary>Fish without a style tag (Wild) fight by tempo.</summary>
        private static FishMotion MotionForBpm(float bpm, Random rng)
        {
            var t = Tuning.Current.FishProfile;
            if (bpm < t.SlowBpm) return FishMotion.Sinker;
            if (bpm > t.FastBpm) return FishMotion.Floater;
            return rng.NextDouble() < 0.5 ? FishMotion.Mixed : FishMotion.Smooth;
        }

        private static float InverseLerp(float a, float b, float v) => Clamp((v - a) / (b - a), 0f, 1f);
        private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}
