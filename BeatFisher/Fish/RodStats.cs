using System.Collections.Generic;
using BeatFisher.Content;

namespace BeatFisher.Fish
{
    /// <summary>The four rod stats players see, each rated −3 … +3 (0 = the original feel; higher is always better).</summary>
    internal enum RodStat
    {
        Handling,
        CatchZone,
        ReelSpeed,
        BiteSpeed,
    }

    /// <summary>
    /// Names, hints and rating tables for the rod stats. A rating picks the multiplier the game uses: Handling → zone speed,
    /// Catch Zone → zone size, Reel Speed → fight length, Bite Speed → wait for bites.
    /// </summary>
    internal static class RodStats
    {
        public const int MinRating = -3;
        public const int MaxRating = 3;

        public static readonly IReadOnlyList<RodStat> All = new[] { RodStat.Handling, RodStat.CatchZone, RodStat.ReelSpeed, RodStat.BiteSpeed };

        /// <summary>BF_RODSTAT_(STAT) in strings.csv, also the rod card's row labels.</summary>
        public static string Name(RodStat stat) => Loc.Get("BF_RODSTAT_" + stat.ToString().ToUpperInvariant());

        public static string Hint(RodStat stat) => Loc.Get("BF_RODSTAT_" + stat.ToString().ToUpperInvariant() + "_HINT");

        /// <summary>The multiplier for a rating (clamped to −3 … +3).</summary>
        public static float Value(RodStat stat, int rating)
        {
            int i = System.Math.Max(MinRating, System.Math.Min(MaxRating, rating)) - MinRating;
            var tables = Tuning.Current.RodStats;
            return stat switch
            {
                RodStat.Handling => tables.Handling[i],
                RodStat.CatchZone => tables.CatchZone[i],
                RodStat.ReelSpeed => tables.ReelSpeed[i],
                _ => tables.BiteSpeed[i],
            };
        }
    }
}
