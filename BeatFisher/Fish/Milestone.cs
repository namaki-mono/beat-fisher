using System;
using System.Collections.Generic;
using System.Linq;
using BeatFisher.Content;
using BeatFisher.Data;

namespace BeatFisher.Fish
{
    /// <summary>
    /// A fishing log goal that can unlock things instead of an angler level (2.7g; what each unlocks is in ladder.json).
    /// It's counted from the Career journal, so most of them also count catches from before the milestone existed.
    /// </summary>
    internal class Milestone
    {
        /// <summary>Its name on the ladder.</summary>
        public string Id { get; }
        /// <summary>The first line of its banner.</summary>
        public string Banner => Loc.Get(_bannerKey);
        private readonly string _bannerKey;
        /// <summary>The count that completes it.</summary>
        public int Target { get; }
        private readonly Func<IReadOnlyList<CatchRecord>, int> _count;
        private readonly Func<int, string> _label;

        private Milestone(string id, string bannerKey, int target, Func<IReadOnlyList<CatchRecord>, int> count, Func<int, string> label)
        {
            Id = id;
            _bannerKey = bannerKey;
            Target = target;
            _count = count;
            _label = label;
        }

        public int Count(IReadOnlyList<CatchRecord> records) => _count(records);

        /// <summary>How a locked item reads: "Golden fish", "12/25 species".</summary>
        public string Label(int count) => _label(count);

        public static readonly Milestone GoldenFish = new Milestone("golden_fish", "BF_MILESTONE_GOLDEN", 1,
            records => records.Count(r => r.Landed && r.TraitKind == FishTrait.Golden), _ => Loc.Get("BF_MILESTONE_GOLDEN_LABEL"));

        public static readonly Milestone GiantFish = new Milestone("giant_fish", "BF_MILESTONE_GIANT", 1,
            records => records.Count(r => r.Landed && r.Giant), _ => Loc.Get("BF_MILESTONE_GIANT_LABEL"));

        public static readonly Milestone SpeciesLogged = new Milestone("species_logged", "BF_MILESTONE_SPECIES", 25,
            records => records.Where(r => r.Landed && r.Species != null).Select(r => r.Species).Distinct().Count(), count => Loc.Get("BF_MILESTONE_SPECIES_LABEL", ("n", count)));

        public static readonly Milestone Escapes = new Milestone("escapes", "BF_MILESTONE_ESCAPES", 25,
            records => records.Count(r => r.Outcome == CatchOutcome.Escaped), count => Loc.Get("BF_MILESTONE_ESCAPES_LABEL", ("n", count)));

        public static readonly IReadOnlyList<Milestone> All = new[] { GoldenFish, GiantFish, SpeciesLogged, Escapes };
    }
}
