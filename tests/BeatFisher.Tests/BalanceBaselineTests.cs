using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BeatFisher.BeatSaver;
using BeatFisher.Core;
using BeatFisher.Data;
using BeatFisher.Fish;
using BeatFisher.Minigame;
using Xunit;
using static BeatFisher.Tests.Golden;

namespace BeatFisher.Tests
{
    /// <summary>The numbers players feel, pinned before they move into data files.</summary>
    public class BalanceBaselineTests
    {
        [Fact]
        public void XpMatchesBaseline()
        {
            var sb = new StringBuilder();
            foreach (float d in new[] { -0.5f, 0f, 0.05f, 0.25f, 0.5f, 0.75f, 1f, 1.5f })
            foreach (float kg in new[] { 0.1f, 1f, 2f, 3.8f, 10f, 40f })
            foreach (bool perfect in new[] { false, true })
            foreach (float trait in new[] { 1f, 1.3f, 1.4f, 2f })
            foreach (float zone in new[] { 0.05f, 0.7f, 1f, 1.3f })
                sb.Append($"catch {F(d)} {F(kg)} {perfect} {F(trait)} {F(zone)} = {XpRules.XpForCatch(d, kg, perfect, trait, XpRules.PerfectMultiplier, zone)} whip {XpRules.XpForCatch(d, kg, perfect, trait, 3f, zone)}\n");
            foreach (float nps in new[] { -1f, 0f, 2f, 5f, 8f, 15f, 20f, 40f })
            foreach (float score in new[] { -0.1f, 0f, 0.5f, 0.85f, 0.93f, 1f, 1.2f })
            foreach (bool fc in new[] { false, true })
                sb.Append($"clear {F(nps)} {F(score)} {fc} = {XpRules.XpForClear(nps, score, fc)}\n");
            for (int level = 1; level <= 40; level++)
                sb.Append($"level {level}: next {XpRules.XpForLevel(level)} total {XpRules.XpToReach(level)} back {XpRules.LevelFor(XpRules.XpToReach(level))} just-short {XpRules.LevelFor(Math.Max(0, XpRules.XpToReach(level) - 1))} title {XpRules.TitleFor(level)}\n");
            sb.Append($"escape {XpRules.XpForEscape()} legacy {XpRules.LegacyClearXp} perfect-share {F(XpRules.PerfectZoneShare)} perfect {F(XpRules.PerfectMultiplier)}\n");
            Check("xp", sb.ToString());
        }

        [Fact]
        public void RodsAndDifficultyMatchBaseline()
        {
            var sb = new StringBuilder();
            foreach (var stat in RodStats.All)
                sb.Append($"{stat}: {string.Join(" ", Enumerable.Range(-5, 11).Select(r => F(RodStats.Value(stat, r))))}\n");
            foreach (CatchDifficulty d in Enum.GetValues(typeof(CatchDifficulty)))
            {
                var t = CatchTuning.For(d);
                sb.Append($"{d}: fish {F(t.FishScale)} zone {F(t.ZoneSize)} loss {F(t.LossScale)} weight {F(t.WeightScale)}\n");
            }
            foreach (var r in RodType.All)
                sb.Append($"{r.Id} '{r.Name}' lv{r.Level} perks [{string.Join(",", r.BarPerks.Select(p => p.Type))}] perfect {(r.PerfectMultiplier == null ? "-" : F(r.PerfectMultiplier.Value))} rerolls {r.TraitRerolls} weight {F(r.WeightMultiplier)} ratings {string.Join(",", RodStats.All.Select(r.Rating))} " +
                    $"speed {F(r.ZoneSpeed)} size {F(r.ZoneSize)} fight {F(r.FightLength)} wait {F(r.WaitTime)} thick {F(r.Thickness)} hex {r.Hex}\n");
            Check("rods", sb.ToString());
        }

        [Fact]
        public void FishMatchBaseline()
        {
            var sb = new StringBuilder();
            foreach (float duration in new[] { 30f, 120f, 180f, 300f, 600f, 1200f })
            foreach (float nps in new[] { 0f, 2f, 5f, 15f, 200f })
            foreach (float seconds in new[] { 0f, 100f, 180f, 1000f })
                sb.Append($"base {F(duration)} {F(nps)} {F(seconds)} = {F(FishWeight.Base(duration, nps, seconds))}\n");
            var rng = new Random(11);
            for (int i = 0; i < 200; i++)
            {
                float variation = FishWeight.RollVariation(rng);
                sb.Append($"variation {F(variation)} giant {FishWeight.IsGiant(variation)}\n");
            }
            foreach (float njs in new[] { -1f, 0f, 4f, 6f, 12f, 16f, 20f, 24f, 26f, 40f })
                sb.Append($"njs {F(njs)} = {F(FishProfileFactory.ZoneScaleForNjs(njs))}\n");

            int seed = 100;
            foreach (var tags in new[] { new List<string>(), new List<string> { "tech", "pop" }, new List<string> { "balanced", "speed", "swing", "pop" }, new List<string> { "anime" } })
            foreach (float nps in new[] { 1f, 4f, 7f, 10f })
            foreach (int duration in new[] { 60, 200, 500 })
            foreach (float bpm in new[] { 90f, 130f, 200f })
            foreach (bool expertPlus in new[] { false, true })
            {
                var map = Map(tags, nps, duration, bpm, expertPlus);
                var p = FishProfileFactory.FromMap(map, map.PublishedVersion, new Random(seed++));
                sb.Append($"map {string.Join("+", tags)} {F(nps)} {duration} {F(bpm)} {expertPlus}: {Species.Classify(map, map.PublishedVersion).Name} | d {F(p.Difficulty)} {p.Motion} {F(p.WeightKg)} kg {p.Trait} giant {p.Giant} zone {F(p.ZoneScale)}\n");
            }
            Check("fish", sb.ToString());
        }

        [Fact]
        public void TraitsMatchBaseline()
        {
            var sb = new StringBuilder();
            foreach (FishTrait t in Enum.GetValues(typeof(FishTrait)))
                sb.Append($"{t}: name '{FishTraits.Name(t)}' xp {F(FishTraits.XpMultiplier(t))} hex {FishTraits.Hex(t)}\n");
            foreach (var family in Species.Families)
            {
                var rng = new Random(21);
                var counts = new Dictionary<FishTrait, int>();
                for (int i = 0; i < 20000; i++)
                {
                    var trait = FishTraits.Roll(family, rng);
                    counts[trait] = counts.TryGetValue(trait, out int n) ? n + 1 : 1;
                }
                sb.Append($"{family.BaseFish}: {string.Join(" ", counts.OrderBy(c => c.Key).Select(c => $"{c.Key}={c.Value}"))}\n");
            }
            var profile = new FishProfile { WeightKg = 3.3f };
            FishTraits.Apply(profile, FishTrait.Chonky);
            sb.Append($"chonky {F(profile.WeightKg)}\n");
            FishTraits.Apply(profile, FishTrait.None);
            sb.Append($"unchonky {F(profile.WeightKg)}\n");
            Check("traits", sb.ToString());
        }

        [Fact]
        public void BiteSchedulesMatchBaseline()
        {
            var sb = new StringBuilder();
            foreach (float wait in new[] { 0.05f, 0.45f, 1f, 1.6f })
            {
                var rng = new Random(31);
                for (int i = 0; i < 40; i++)
                {
                    var s = BiteSchedule.Create(wait, rng);
                    sb.Append($"wait {F(wait)}: bite {F(s.BiteAt)} nibbles {string.Join(" ", s.Nibbles.Select(F))}\n");
                }
            }
            sb.Append($"instant {F(BiteSchedule.Instant().BiteAt)}\n");
            Check("bites", sb.ToString());
        }

        [Fact]
        public void SpeciesMatchBaseline()
        {
            var sb = new StringBuilder();
            foreach (var f in Species.Families)
                sb.Append($"{f.StyleTag ?? "(wild)"} '{f.Label}' {f.Commonness} {f.Motion} [{string.Join(",", f.Favorites)}]\n");
            foreach (var g in Species.Genres)
                sb.Append($"{g.Tag} '{g.Name}' '{g.Adjective}' {g.Commonness}\n");
            foreach (var v in Species.Variants)
                sb.Append($"{v.Name} | {v.Hint}\n");
            Check("species", sb.ToString());
        }

        private static MapDetail Map(List<string> tags, float nps, int duration, float bpm, bool expertPlus)
        {
            var diffs = new List<MapDifficulty>
            {
                new MapDifficulty { Characteristic = "Standard", Difficulty = "Normal", Nps = nps / 2f, Njs = 10f, Seconds = duration },
                new MapDifficulty { Characteristic = "Standard", Difficulty = expertPlus ? "ExpertPlus" : "Expert", Nps = nps, Njs = 12f + nps * 1.5f, Seconds = duration },
                new MapDifficulty { Characteristic = "OneSaber", Difficulty = "Expert", Nps = nps * 3f, Njs = 30f, Seconds = duration },
            };
            return new MapDetail
            {
                Tags = tags,
                Metadata = new MapMetadata { Bpm = bpm, Duration = duration },
                Versions = new List<MapVersion> { new MapVersion { State = "Published", Diffs = diffs } },
            };
        }
    }

    /// <summary>The worked examples the docs quote, so a formula and its explanation can't quietly part ways.</summary>
    public class DocumentedExampleTests
    {
        [Fact] public void MedianFishIsAbout23Xp() => Assert.Equal(23, XpRules.XpForCatch(0.5f, 3.8f, false));
        [Fact] public void AFishFromAnOwnedMapPaysAFifth()
        {
            Assert.Equal(60, XpRules.XpForCatch(1f, 4f, false));
            Assert.Equal(12, XpRules.XpForCatch(1f, 4f, false, ownedMap: true));
            Assert.Equal(3, XpRules.XpForEscape());
            Assert.Equal(1, XpRules.XpForEscape(ownedMap: true));
        }
        [Fact] public void ClearAt5NpsAnd85PercentIs44Xp() => Assert.Equal(44, XpRules.XpForClear(5f, 0.85f, false));
        [Fact] public void FullComboAt8NpsAnd93PercentIs94Xp() => Assert.Equal(94, XpRules.XpForClear(8f, 0.93f, true));
        [Fact] public void ThreeMinutesAt5NpsWeighs3Point1Kg() => Assert.Equal(3.1f, FishWeight.Base(180f, 5f, 180f), 3);
        [Fact] public void Njs20ShrinksTheZoneTo92Percent() => Assert.Equal(0.92f, FishProfileFactory.ZoneScaleForNjs(20f), 2);
        [Fact] public void Njs6GrowsTheZoneTo130Percent() => Assert.Equal(1.3f, FishProfileFactory.ZoneScaleForNjs(6f), 3);
        [Fact] public void TheLogHas336Species() => Assert.Equal(336, Species.Variants.Count);
    }
}
