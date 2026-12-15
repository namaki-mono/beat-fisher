using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using BeatFisher.BeatSaver;
using BeatFisher.Data;
using BeatFisher.Fish;
using Xunit;

namespace BeatFisher.Tests
{
    /// <summary>What players can pick and when it unlocks, pinned while the catalogs move to data files.</summary>
    public class CatalogBaselineTests
    {
        private static readonly float[] Nps = { 0f, 2f, 4f, 4.5f, 6.9f, 7f, 12f };

        [Fact]
        public void BaitsMatchBaseline()
        {
            var sb = new StringBuilder();
            foreach (var bait in Bait.All)
            {
                var query = new PondQuery();
                bait.Apply(query, "dubstep");
                // Fresh Catch's date moves with the clock
                string filters = Regex.Replace(query.ToQueryString(), @"from=[^&]+", "from=(3 months ago)");
                string accepts = string.Join("", Nps.Select(n => bait.Accepts(MapAt(n)) ? "y" : "n"));
                sb.Append($"{bait.Id} '{bait.Name}' '{bait.Description}' {ColorHex(bait)} lv{bait.Level} mod {bait.RequiredMod ?? "-"} '{bait.RequiredModName ?? "-"}' genre {bait.Choice != null}\n");
                sb.Append($"  label '{Bait.Label(bait.Id, "dubstep")}' filters {filters} accepts {accepts}\n");
            }
            sb.Append($"default genre {Bait.DefaultGenre}, unknown id finds {Bait.Find("nope").Id}\n");
            Golden.Check("baits", sb.ToString());
        }

        [Fact]
        public void TheLadderMatchesBaseline()
        {
            var unlocks = new List<(int level, string item)>();
            unlocks.AddRange(RodType.All.Select(r => (r.Level, $"rod {r.Id} '{r.Name}'")));
            unlocks.AddRange(Bait.All.Select(b => (b.Level, $"bait {b.Id} '{b.Name}'")));
            unlocks.AddRange(Cosmetics.Slots.Select(s => (Cosmetics.Level(s), $"look {s} '{Cosmetics.UnlockName(s)}'")));
            unlocks.AddRange(Skin.All.Select(s => (s.Level, $"{s.Kind} {s.Id} '{s.Name}'{Milestone(s.Milestone)}")));
            unlocks.AddRange(Decoration.All.Select(d => (d.Level, $"decoration {d.Id} '{d.Name}'{Milestone(d.Milestone)}")));

            var sb = new StringBuilder();
            foreach (var group in unlocks.GroupBy(u => u.level).OrderBy(g => g.Key))
                foreach (var unlock in group.OrderBy(u => u.item, StringComparer.Ordinal))
                    sb.Append($"{group.Key}: {unlock.item}\n");
            Golden.Check("ladder", sb.ToString());
        }

        [Fact]
        public void MilestonesMatchBaseline()
        {
            var records = new List<CatchRecord>();
            string[] tags = { "tech", "pop", "dance", "rock", "anime" };
            for (int i = 0; i < 60; i++)
            {
                records.Add(new CatchRecord
                {
                    Outcome = i % 4 == 0 ? CatchOutcome.Escaped : i % 3 == 0 ? CatchOutcome.Kept : CatchOutcome.Released,
                    Trait = i == 7 ? "Golden" : null,
                    Giant = i == 11,
                    Tags = new List<string> { tags[i % tags.Length], i % 2 == 0 ? "balanced" : "speed" },
                    MaxNps = 1f + i % 9,
                });
            }

            var sb = new StringBuilder();
            foreach (int count in new[] { 0, 6, 8, 12, 60 })
            {
                var some = records.Take(count).ToList();
                foreach (var m in BeatFisher.Fish.Milestone.All)
                    sb.Append($"{count} records: '{m.Banner}' target {m.Target} count {m.Count(some)} label '{m.Label(m.Count(some))}'\n");
            }
            Golden.Check("milestones", sb.ToString());
        }

        private static string Milestone(Milestone milestone) => milestone == null ? "" : $" by '{milestone.Banner}'";

        private static string ColorHex(Bait bait) => "#" + UnityEngine.ColorUtility.ToHtmlStringRGB(bait.Color);

        private static MapDetail MapAt(float nps) => new MapDetail
        {
            Versions = new List<MapVersion>
            {
                new MapVersion { State = "Published", Diffs = new List<MapDifficulty> { new MapDifficulty { Characteristic = "Standard", Difficulty = "Expert", Nps = nps } } },
            },
        };
    }
}
