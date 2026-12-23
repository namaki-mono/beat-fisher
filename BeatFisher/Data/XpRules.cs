using System;
using BeatFisher.Content;

namespace BeatFisher.Data
{
    /// <summary>
    /// The XP formulas, level curve and titles. Unity-free so tests and balance sims can compile them;
    /// <see cref="Angler"/> holds the player's progress and pays out with these.
    /// </summary>
    internal static class XpRules
    {
        private static ProgressionTuning T => Tuning.Current.Progression;

        /// <summary>XP for a fish that got away.</summary>
        public static int XpForEscape(bool ownedMap = false) => CeilToInt(T.EscapeXp * Share(ownedMap) - 0.001f);
        /// <summary>What a clear paid before clear XP depended on the map and score; older clears count as this.</summary>
        public const int LegacyClearXp = 40;
        /// <summary>Share of the fight the fish must spend in the catch zone for a perfect catch.</summary>
        public static float PerfectZoneShare => T.PerfectZoneShare;
        /// <summary>What a perfect catch multiplies the catch XP by (the Twitchy Rod pays more).</summary>
        public static float PerfectMultiplier => T.PerfectMultiplier;

        /// <summary>The levels that bring a new title; each is BF_TITLE_(LEVEL) in strings.csv.</summary>
        private static readonly int[] TitleLevels = { 1, 2, 3, 5, 7, 10, 13, 16, 20, 25, 30 };

        /// <summary>
        /// XP for landing a fish: 5 × fish difficulty factor (1 + 2d + 3d³: 1–6, steep at the top so frantic fish pay well)
        /// × weight factor (kg / 2, at least 1 kg) ÷ the map's NJS zone scale (a smaller zone pays more)
        /// × 1.5 for a perfect catch (×3 with the Twitchy Rod) × the fish's trait (1.3–2), rounded up. A median fish (difficulty 0.5, 3.8 kg,
        /// NJS 16) is about 23. The catch difficulty setting and the weight rods pay through the fish's weight.
        /// A fish from the player's own installed maps pays only a share, so keeping a few that pay well isn't worth it.
        /// </summary>
        public static int XpForCatch(float fishDifficulty, float weightKg, bool perfect, float traitMultiplier = 1f,
            float? perfectMultiplier = null, float zoneScale = 1f, bool ownedMap = false)
        {
            float d = Clamp01(fishDifficulty);
            var t = T;
            float xp = t.CatchXpBase * (1f + t.CatchXpLinear * d + t.CatchXpCubic * d * d * d) * (Math.Max(weightKg, t.CatchXpMinKg) / t.CatchXpKgDivisor);
            xp *= traitMultiplier / Math.Max(0.1f, zoneScale);
            if (perfect) xp *= perfectMultiplier ?? t.PerfectMultiplier;
            return Math.Max(1, CeilToInt(xp * Share(ownedMap) - 0.001f));
        }

        /// <summary>
        /// XP a clear is worth: 10 × (1 + notes per second of the played difficulty) × score share² (modified score
        /// over the max, so No Fail and the like count against it) × 1.2 for a full combo, rounded up.
        /// E.g. 5 NPS at 85% is 44; 8 NPS at 93% with a full combo is 94.
        /// </summary>
        public static int XpForClear(float nps, float scoreShare, bool fullCombo)
        {
            float performance = Clamp01(scoreShare);
            var t = T;
            float xp = t.ClearXpBase * (1f + Math.Min(Math.Max(nps, 0f), t.ClearXpMaxNps)) * performance * performance;
            if (fullCombo) xp *= t.FullComboMultiplier;
            return CeilToInt(xp - 0.001f);
        }

        public static string TitleFor(int level)
        {
            int titleLevel = TitleLevels[0];
            foreach (int minLevel in TitleLevels)
                if (level >= minLevel) titleLevel = minLevel;
            return Loc.Get("BF_TITLE_" + titleLevel);
        }

        /// <summary>XP needed to get from <paramref name="level"/> to the next.</summary>
        public static int XpForLevel(int level) => T.XpPerLevelBase + T.XpPerLevelStep * (level - 1);

        /// <summary>Total XP needed to reach <paramref name="level"/>.</summary>
        public static int XpToReach(int level)
        {
            int total = 0;
            for (int l = 1; l < level; l++) total += XpForLevel(l);
            return total;
        }

        public static int LevelFor(int totalXp)
        {
            int level = 1;
            while (totalXp >= XpToReach(level + 1)) level++;
            return level;
        }

        private static float Share(bool ownedMap) => ownedMap ? T.OwnedMapXpShare : 1f;
        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        private static int CeilToInt(float v) => (int)Math.Ceiling(v);
    }
}
