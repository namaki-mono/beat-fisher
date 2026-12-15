using System;
using System.Collections.Generic;
using System.Globalization;

namespace BeatFisher.BeatSaver
{
    /// <summary>
    /// Which maps are in the pond. One object so baits and filters only add fields here.
    /// Unset fields are left out of the request.
    /// </summary>
    internal class PondQuery
    {
        /// <summary>Minimum BeatSaver rating, 0..1.</summary>
        public float MinRating { get; set; }
        public int MinUpvotes { get; set; }

        /// <summary>BeatSaver tag query: ',' = and, '|' = or, '!' prefix = exclude.</summary>
        public string Tags { get; set; }
        /// <summary>At least one difficulty at or above this NPS.</summary>
        public float? MinNps { get; set; }
        /// <summary>At least one difficulty at or below this NPS (not all of them).</summary>
        public float? MaxNps { get; set; }
        /// <summary>Song length bounds, in seconds.</summary>
        public int? MinDuration { get; set; }
        public int? MaxDuration { get; set; }
        /// <summary>All, Ranked, BeatLeader or ScoreSaber.</summary>
        public string Leaderboard { get; set; }
        /// <summary>Only maps BeatSaver's curators have picked.</summary>
        public bool Curated { get; set; }
        /// <summary>Upload date bounds (UTC).</summary>
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        /// <summary>Only maps with all five Standard difficulties.</summary>
        public bool FullSpread { get; set; }
        /// <summary>Only maps that use these mods.</summary>
        public bool Chroma { get; set; }
        public bool Noodle { get; set; }
        public bool Vivify { get; set; }

        /// <summary>Adds tags that must match as well as any already set ("tech" + "!dance" = "tech,!dance").</summary>
        public void AddTags(string tags) => Tags = string.IsNullOrEmpty(Tags) ? tags : Tags + "," + tags;

        public string ToQueryString()
        {
            // Leaving out "automapper" excludes AI-generated maps (true = include them, false = only them).
            var parts = new List<string>
            {
                "q=",
                "order=Random",
                "minRating=" + MinRating.ToString("0.###", CultureInfo.InvariantCulture),
                "minUpVotes=" + MinUpvotes.ToString(CultureInfo.InvariantCulture),
            };
            if (!string.IsNullOrEmpty(Tags)) parts.Add("tags=" + Uri.EscapeDataString(Tags));
            if (MinNps.HasValue) parts.Add("minNps=" + MinNps.Value.ToString("0.##", CultureInfo.InvariantCulture));
            if (MaxNps.HasValue) parts.Add("maxNps=" + MaxNps.Value.ToString("0.##", CultureInfo.InvariantCulture));
            if (MinDuration.HasValue) parts.Add("minDuration=" + MinDuration.Value.ToString(CultureInfo.InvariantCulture));
            if (MaxDuration.HasValue) parts.Add("maxDuration=" + MaxDuration.Value.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(Leaderboard)) parts.Add("leaderboard=" + Leaderboard);
            if (Curated) parts.Add("curated=true");
            if (From.HasValue) parts.Add("from=" + Date(From.Value));
            if (To.HasValue) parts.Add("to=" + Date(To.Value));
            if (FullSpread) parts.Add("fullSpread=true");
            if (Chroma) parts.Add("chroma=true");
            if (Noodle) parts.Add("noodle=true");
            if (Vivify) parts.Add("vivify=true");
            return string.Join("&", parts);
        }

        public override string ToString() => ToQueryString();

        private static string Date(DateTime utc) => utc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
    }
}
