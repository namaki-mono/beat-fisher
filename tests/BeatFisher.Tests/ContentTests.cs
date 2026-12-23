using System;
using System.Collections.Generic;
using System.Linq;
using BeatFisher.Content;
using BeatFisher.Fish;
using BeatFisher.Minigame;
using BeatFisher.Minigame.Perks;
using Xunit;

namespace BeatFisher.Tests
{
    /// <summary>What ships has to be valid, and overrides have to do what the content guide says.</summary>
    public class ContentTests : IDisposable
    {
        public void Dispose() => Reset();

        private static void Reset() => Assert.True(ContentDb.TryApply(null, null, null, null, null, out _));

        private static List<string> Apply(string rods = null, string baits = null, string ladder = null, string strings = null, string balance = null)
        {
            ContentDb.TryApply(balance, rods, baits, ladder, strings, out var errors);
            return errors;
        }

        private const string TurboLook = "\"look\": { \"handle\": \"#112233\", \"reel\": \"#445566\", \"blank\": \"#778899\" }";
        private const string TurboLadder = "{ \"milestones\": { \"giant_fish\": [\"decor:plaque\", \"rod:turbo\"] } }";
        private const string TurboText = "BF_ROD_TURBO_NAME,,Turbo Rod\nBF_ROD_TURBO_DESC,,Up to ×{maxRate}! Weigh ×{weight}. Pull {pull}.\n";

        private static string TurboRod(string perks) =>
            "{ \"rods\": [{ \"id\": \"turbo\", \"ratings\": { \"handling\": 2 }, \"weightMultiplier\": 0.9, \"barPerks\": " + perks + ", " + TurboLook + " }] }";

        [Fact]
        public void TheShippedContentIsValid()
        {
            var errors = new List<string>();
            ContentValidator.CheckCatalogs(RodType.All, Bait.All, Loc.SheetText, errors);
            Assert.Empty(errors);
        }

        [Theory]
        [InlineData("twig", "Twig Rod", "A trusty starter.")]
        [InlineData("bamboo", "Bamboo Rod", "Light and springy.")]
        [InlineData("magnet", "Magnet Rod", "The catch zone follows the fish. Fish weight ×0.7.")]
        [InlineData("carbon", "Carbon Rod", "Sleek and fast.")]
        [InlineData("heavy", "Heavy Rod", "Slow and stubborn. Fish weight ×1.2.")]
        [InlineData("whip", "Twitchy Rod", "Perfect catches pay ×3 XP.")]
        [InlineData("lucky", "Lucky Rod", "Higher chance of rare fish types.")]
        [InlineData("combo", "Combo Rod", "Stay on the fish and the reel speeds up to ×2 faster.")]
        [InlineData("glass", "Glass Rod", "Fragile! Lose the fish for 1.2s and the line snaps. Fish weight ×1.4.")]
        public void RodsKeepTheirWords(string id, string name, string description)
        {
            var rod = RodType.Find(id);
            Assert.Equal(name, rod.Name);
            Assert.Equal(description, rod.Description);
        }

        [Fact]
        public void PerkDefaultsMatchTheShippedRods()
        {
            var combo = (ComboPerk)RodType.Find("combo").BarPerks.Single();
            var fresh = new ComboPerk();
            Assert.Equal((fresh.StartRate, fresh.NormalAfter, fresh.Ramp, fresh.MaxRate), (combo.StartRate, combo.NormalAfter, combo.Ramp, combo.MaxRate));
            Assert.Equal(new MagnetPerk().Pull, ((MagnetPerk)RodType.Find("magnet").BarPerks.Single()).Pull);
            Assert.Equal(new GlassPerk().SnapSeconds, ((GlassPerk)RodType.Find("glass").BarPerks.Single()).SnapSeconds);
        }

        [Fact]
        public void ANewRodNeedsOnlyDataFiles()
        {
            Assert.Empty(Apply(TurboRod("[{ \"type\": \"combo\", \"maxRate\": 3 }, { \"type\": \"magnet\", \"pull\": 0.5 }]"), ladder: TurboLadder, strings: TurboText));
            var rod = RodType.Find("turbo");
            Assert.Contains(rod, RodType.All);
            Assert.Equal("Turbo Rod", rod.Name);
            Assert.Equal("Up to ×3! Weigh ×0.9. Pull 0.5.", rod.Description);
            Assert.Same(Milestone.GiantFish, rod.Unlock.Milestone);
            Assert.Contains(Unlockables.All, u => u.UnlockId == "rod:turbo");
        }

        [Fact]
        public void CombinedPerksBothWork()
        {
            var both = new BarPerk[] { new ComboPerk { MaxRate = 3f }, new MagnetPerk { Pull = 0.5f } };
            var fish = new FishProfile { Difficulty = 0.5f, Motion = FishMotion.Smooth, WeightKg = 3f };
            var game = new CatchMinigame(fish, CatchTuning.For(CatchDifficulty.Normal), 1f, new Random(5), 1f, 1f, both);
            bool sawLevel = false;
            for (int i = 0; i < 7200 && game.Result == CatchResult.Ongoing; i++)
            {
                game.Tick(1f / 60f, 0f, BarControlMode.Velocity);   // hands off: only the magnet moves the zone toward the fish
                sawLevel |= game.PerkLevel(both[0]) > 0f;
            }
            Assert.Equal(CatchResult.Caught, game.Result);
            Assert.True(sawLevel, "the combo never built up");
        }

        [Fact]
        public void AnOverrideChangesOnlyWhatItLists()
        {
            Assert.Empty(Apply("{ \"rods\": [{ \"id\": \"glass\", \"barPerks\": [{ \"type\": \"glass\", \"snapSeconds\": 3 }] }] }"));
            var glass = RodType.Find("glass");
            Assert.Equal(3f, ((GlassPerk)glass.BarPerks.Single()).SnapSeconds);
            Assert.Equal(1.4f, glass.WeightMultiplier);
            Assert.Contains("for 3s", glass.Description);
            Reset();
            Assert.Equal(1.2f, ((GlassPerk)RodType.Find("glass").BarPerks.Single()).SnapSeconds);
        }

        [Fact]
        public void BaitsWorkFromData()
        {
            string baits = "{ \"baits\": [{ \"id\": \"odd\", \"color\": \"#123456\", \"filter\": { \"tags\": \"tech\", \"minNps\": 5 } }] }";
            string ladder = "{ \"levels\": { \"9\": [\"bait:short\", \"bait:long\", \"bait:odd\"] } }";
            string strings = "BF_BAIT_ODD_NAME,,Odd Bait\nBF_BAIT_ODD_DESC,,Strange ones.\n";
            Assert.Empty(Apply(baits: baits, ladder: ladder, strings: strings));
            var query = new BeatFisher.BeatSaver.PondQuery();
            Bait.Find("odd").Apply(query);
            Assert.Contains("tags=tech", query.ToQueryString());
            Assert.Contains("minNps=5", query.ToQueryString());
            Assert.Equal(9, Bait.Find("odd").Level);
        }

        [Fact]
        public void RetiredBaitsStillNameOldCatchesButAreNotOffered()
        {
            Assert.Equal("Fishy Bait", Bait.Label("fishy"));
            Assert.Equal("Mystery Bait", Bait.Label("mystery"));
            Assert.DoesNotContain(Bait.All, b => b.Id == "fishy");
            Assert.True(Bait.Find("fishy").Retired);
            Assert.Equal("classic", Bait.Find("never-existed").Id);
        }

        [Fact]
        public void OldIdsFindTheirItem()
        {
            Assert.Empty(Apply("{ \"rods\": [{ \"id\": \"twig\", \"aliases\": [\"stick\"] }] }"));
            Assert.Equal("twig", RodType.Find("stick").Id);
        }

        [Theory]
        // Rods
        [InlineData("{ \"rods\": [{ \"id\": \"twig\", \"ratings\": { \"handling\": 9 } }] }", null, null, "rating 9")]
        [InlineData("{ \"rods\": [{ \"id\": \"twig\", \"ratngs\": {} }] }", null, null, "ratngs")]
        [InlineData("{ \"rods\": [{ \"id\": \"twig\", \"look\": { \"reel\": \"red\" } }] }", null, null, "\\\"red\\\" isn't a color")]
        [InlineData("{ \"rods\": [{ \"id\": \"twig\", \"weightMultiplier\": 0 }] }", null, null, "weightMultiplier")]
        [InlineData("{ \"rods\": [{ \"id\": \"twig\", \"barPerks\": [{ \"type\": \"lazer\" }] }] }", null, null, "unknown perk \\\"lazer\\\"")]
        [InlineData("{ \"rods\": [{ \"id\": \"twig\", \"barPerks\": [{ \"type\": \"glass\", \"snapSecs\": 1 }] }] }", null, null, "snapSecs")]
        [InlineData("{ \"rods\": [{ \"id\": \"twig\", \"barPerks\": [{ \"type\": \"glass\", \"snapSeconds\": 0 }] }] }", null, null, "snapSeconds must be above 0")]
        [InlineData("{ \"rods\": [{ \"id\": \"twig\", \"barPerks\": [{ \"type\": \"combo\" }, { \"type\": \"combo\" }] }] }", null, null, "twice")]
        [InlineData("{ \"rods\": [{ \"id\": \"mod:rod\" }] }", null, null, "pack:item prefix is reserved")]
        [InlineData("{ \"rod\": [] }", null, null, "needs a \\\"rods\\\" list")]
        [InlineData("{ \"rods\": [", null, null, "rods.json")]
        // Baits
        [InlineData(null, "{ \"baits\": [{ \"id\": \"tech\", \"color\": \"blue\" }] }", null, "\\\"blue\\\" isn't a color")]
        [InlineData(null, "{ \"baits\": [{ \"id\": \"tech\", \"filter\": { \"minNPS2\": 3 } }] }", null, "minNPS2")]
        [InlineData(null, "{ \"baits\": [{ \"id\": \"tech\", \"filter\": { \"minNps\": 9, \"maxNps\": 2 } }] }", null, "minNps is above")]
        [InlineData(null, "{ \"baits\": [{ \"id\": \"tech\", \"choice\": \"mapper\" }] }", null, "no choice \\\"mapper\\\"")]
        [InlineData(null, "{ \"baits\": [{ \"id\": \"local\", \"source\": \"disk\" }] }", null, "no source \\\"disk\\\"")]
        [InlineData(null, "{ \"baits\": [{ \"id\": \"local\", \"filter\": { \"minNps\": 5 } }] }", null, "can't have a filter")]
        [InlineData(null, "{ \"baits\": [{ \"id\": \"local\", \"choice\": \"genre\" }] }", null, "can't have a filter")]
        // A new item without the rest of what it needs
        [InlineData("{ \"rods\": [{ \"id\": \"new\", \"look\": { \"handle\": \"#000000\", \"reel\": \"#000000\", \"blank\": \"#000000\" } }] }", null, null, "BF_ROD_NEW_NAME")]
        [InlineData("{ \"rods\": [{ \"id\": \"new\", \"look\": { \"handle\": \"#000000\", \"reel\": \"#000000\", \"blank\": \"#000000\" } }] }", null, null, "\\\"rod:new\\\" isn't on the ladder")]
        [InlineData(null, "{ \"baits\": [{ \"id\": \"new\", \"color\": \"#000000\" }] }", null, "BF_BAIT_NEW_DESC")]
        [InlineData(null, null, "{ \"levels\": { \"3\": [\"rod:nope\"] } }", "nothing called \\\"rod:nope\\\"")]
        public void MistakesGetClearErrorsAndChangeNothing(string rods, string baits, string ladder, string mentions)
        {
            mentions = mentions.Replace("\\\"", "\"");
            var errors = Apply(rods, baits, ladder);
            Assert.NotEmpty(errors);
            Assert.Contains(mentions, string.Join("\n", errors));
            Assert.Equal(1.4f, RodType.Find("glass").WeightMultiplier);
            Assert.Equal(9, RodType.All.Count);
            Assert.Equal("Twig Rod", RodType.Starter.Name);
        }

        [Fact]
        public void OnePerkLookPerBarPart()
        {
            // Two perks that both claim the zone would fight over it
            var problems = BarPerks.Problems(new BarPerk[] { new ComboPerk { Type = "combo" }, new ClashingPerk { Type = "clash" } }).ToList();
            Assert.Contains(problems, p => p.Contains("combo and clash") && p.Contains("zone"));
        }

        [Fact]
        public void ATokenTheRodCantFillIsAnError()
        {
            var errors = Apply(TurboRod("[]"), ladder: TurboLadder, strings: TurboText);
            Assert.Contains(errors, e => e.Contains("{maxRate}") && e.Contains("no such number"));
        }

        [Fact]
        public void ABadFileStopsAllOfTheOverrides()
        {
            var errors = Apply("{ \"rods\": [{ \"id\": \"glass\", \"weightMultiplier\": 9 }] }", balance: "{ \"fight\": { \"gainRat\": 1 } }");
            Assert.Contains(errors, e => e.Contains("gainRat"));
            Assert.Equal(1.4f, RodType.Find("glass").WeightMultiplier);
        }

        [Fact]
        public void ReloadingWithNoOverridesClearsThem()
        {
            Assert.Empty(Apply(TurboRod("[{ \"type\": \"combo\" }, { \"type\": \"magnet\" }]"), ladder: TurboLadder, strings: TurboText, balance: "{ \"fight\": { \"gainRate\": 0.5 } }"));
            Assert.Equal(0.5f, Tuning.Current.Fight.GainRate);
            Reset();
            Assert.Equal(0.1f, Tuning.Current.Fight.GainRate);
            Assert.DoesNotContain(RodType.All, r => r.Id == "turbo");
            Assert.False(Loc.Has("BF_ROD_TURBO_NAME"));
            Assert.Equal("skin:chest", Ladder.Current.Entries.First(e => e.unlock.Milestone == Milestone.GoldenFish).id);
        }

        private sealed class ClashingPerk : BarPerk
        {
            public override BarPart Part => BarPart.Zone;
        }
    }
}
