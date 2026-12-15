using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BeatFisher.Content;
using BeatFisher.Core;
using BeatFisher.Data;
using BeatFisher.Minigame;
using Xunit;

[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace BeatFisher.Tests
{
    /// <summary>
    /// Values from code the tests can't compile (casting and the casting spot need Unity), pinned as they were before the
    /// move to balance.json. A deliberate change updates this table too.
    /// </summary>
    public class UnityBoundValueTests
    {
        [Fact]
        public void CastingKeepsItsValues()
        {
            var c = Tuning.Current.Casting;
            var expected = new (string name, float actual, float value)[]
            {
                ("SwingWindow", c.SwingWindow, 0.2f), ("SwingSpan", c.SwingSpan, 0.08f), ("MinSpeed", c.MinSpeed, 2.5f),
                ("MaxSwingSpeed", c.MaxSwingSpeed, 26f), ("Lift", c.Lift, 20f), ("MinPitch", c.MinPitch, 20f),
                ("MaxPitch", c.MaxPitch, 50f), ("DesktopPitch", c.DesktopPitch, 31f), ("DesktopMaxSpeed", c.DesktopMaxSpeed, 19f),
                ("Gravity", c.Gravity, 14f), ("AirDrag", c.AirDrag, 0.25f),
            };
            foreach (var (name, actual, value) in expected) Assert.True(actual == value, $"{name}: {actual}, expected {value}");
        }

        [Fact]
        public void BitesAndTheCastingSpotKeepTheirValues()
        {
            var b = Tuning.Current.Bites;
            var s = Tuning.Current.CastingSpot;
            Assert.Equal(1f, b.BiteWindow);
            Assert.Equal(0.45f, b.NibbleWindow);
            Assert.Equal(0.2f, s.WeightRange);
            Assert.Equal(0.06f, s.WeightNoise);
            Assert.Equal(0.1f, s.FightRange);
            Assert.Equal(0.03f, s.FightNoise);
        }
    }

    /// <summary>A bad file has to fail loudly and change nothing. (These swap the numbers in force, so the assembly turns off parallel runs.)</summary>
    public class TuningOverrideTests : IDisposable
    {
        public void Dispose() => Tuning.ResetToEmbedded();

        [Fact]
        public void AnOverrideOnlyNeedsWhatItChanges()
        {
            Assert.True(Tuning.TryApplyOverride("{ \"fight\": { \"gainRate\": 0.5 } }", out var errors), string.Join("; ", errors));
            Assert.Equal(0.5f, Tuning.Current.Fight.GainRate);
            Assert.Equal(0.08f, Tuning.Current.Fight.LossRate);
            Assert.Equal(120, XpRules.XpForLevel(1));
        }

        [Fact]
        public void OverridesCanHaveComments()
        {
            Assert.True(Tuning.TryApplyOverride("// faster fights\n{ \"fight\": { \"gainRate\": 0.5 } // doubled\n }", out var errors), string.Join("; ", errors));
            Assert.Equal(0.5f, Tuning.Current.Fight.GainRate);
        }

        [Fact]
        public void AnOverrideReachesTheCodeUsingIt()
        {
            Assert.Equal(120, XpRules.XpForLevel(1));
            Assert.True(Tuning.TryApplyOverride("{ \"progression\": { \"xpPerLevelBase\": 200 } }", out _));
            Assert.Equal(200, XpRules.XpForLevel(1));
            Tuning.ResetToEmbedded();
            Assert.Equal(120, XpRules.XpForLevel(1));
        }

        [Fact]
        public void TablesAreReplacedWhole()
        {
            Assert.True(Tuning.TryApplyOverride("{ \"rodStats\": { \"handling\": [1, 2, 3, 4, 5, 6, 7] } }", out var errors), string.Join("; ", errors));
            Assert.Equal(7, Tuning.Current.RodStats.Handling.Length);
            Assert.Equal(1f, Tuning.Current.RodStats.Handling[0]);
        }

        [Theory]
        [InlineData("{ \"fight\": { \"gainRat\": 0.5 } }", "gainRat")]
        [InlineData("{ \"figth\": { \"gainRate\": 0.5 } }", "figth")]
        [InlineData("{ \"fight\": { \"gainRate\": \"fast\" } }", "fast")]
        [InlineData("{ \"fight\": { \"gainRate\": 0 } }", "fight.gainRate")]
        [InlineData("{ \"fight\": { \"gainRate\": 0.5 ", "")]
        [InlineData("{ \"rodStats\": { \"handling\": [1, 2, 3] } }", "rodStats.handling")]
        [InlineData("{ \"traits\": { \"goldenChance\": 3 } }", "traits.goldenChance")]
        [InlineData("{ \"bites\": { \"minWait\": 20 } }", "bites.minWait")]
        [InlineData("{ \"fight\": { \"maxZoneSize\": 2 } }", "fight.maxZoneSize")]
        [InlineData("{ \"traits\": { \"xp\": { \"sparkly\": 2 } } }", "sparkly")]
        public void BadOverridesAreRejectedAndChangeNothing(string json, string mentions)
        {
            Assert.False(Tuning.TryApplyOverride(json, out var errors));
            Assert.NotEmpty(errors);
            Assert.Contains(mentions, string.Join(" ", errors));
            Assert.Equal(0.1f, Tuning.Current.Fight.GainRate);
            Assert.Equal(7, Tuning.Current.RodStats.Handling.Length);
        }

        [Fact]
        public void EveryErrorIsReportedAtOnce()
        {
            Assert.False(Tuning.TryApplyOverride("{ \"fight\": { \"gainRat\": 1, \"lossRat\": 1 } }", out var errors));
            Assert.Equal(2, errors.Count);
        }

        [Fact]
        public void AMissingValueIsAnError()
        {
            var json = Newtonsoft.Json.Linq.JObject.Parse(EmbeddedBalance());
            ((Newtonsoft.Json.Linq.JObject)json["fight"]).Remove("gainRate");
            Assert.Null(Tuning.Parse(json.ToString(), null, out var errors));
            Assert.Contains("gainRate", string.Join(" ", errors));
        }

        private static string EmbeddedBalance()
        {
            using (var stream = typeof(Tuning).Assembly.GetManifestResourceStream("BeatFisher.Content.balance.json"))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }
    }

}
