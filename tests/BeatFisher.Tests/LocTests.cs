using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BeatFisher.Content;
using Xunit;

namespace BeatFisher.Tests
{
    public class LocTests : IDisposable
    {
        public void Dispose()
        {
            Loc.External = null;
            Loc.SetOverlay(null);
        }

        private static KeyValuePair<string, object> Token(string name, object value) => new KeyValuePair<string, object>(name, value);

        [Fact]
        public void TheSheetIsWellFormed()
        {
            var rows = Loc.ParseCsv(Loc.EmbeddedSheet());
            Assert.StartsWith("Polyglot", rows[0][0]);
            foreach (var row in rows)
            {
                Assert.True(row.Count == Loc.SheetColumns, $"{row[0]} has {row.Count} columns, needs {Loc.SheetColumns}");
                if (row == rows[0]) continue;
                Assert.StartsWith("BF_", row[0]);
                Assert.NotEqual("", row[2]);
            }
            var keys = rows.Skip(1).Select(r => r[0]).ToList();
            Assert.Equal(keys.Count, keys.Distinct().Count());
        }

        [Fact]
        public void AnUnknownKeyShowsItself() => Assert.Equal("BF_NOPE", Loc.Get("BF_NOPE"));

        [Fact]
        public void TheGameComesBeforeOurEnglishAndTheOverlayBeforeBoth()
        {
            Loc.External = key => key == "BF_A" ? "from the game" : null;
            Assert.Equal("from the game", Loc.Get("BF_A"));
            Assert.Equal("BF_B", Loc.Get("BF_B"));
            Loc.SetOverlay(new Dictionary<string, string> { ["BF_A"] = "overlay", ["BF_B"] = "new" });
            Assert.Equal("overlay", Loc.Get("BF_A"));
            Assert.Equal("new", Loc.Get("BF_B"));
            Assert.True(Loc.Has("BF_B"));
        }

        [Fact]
        public void TokensFillInWithPlainNumbers()
        {
            Assert.Equal("Weigh ×1.2, 1.5 s, ×3", Loc.Fill("Weigh ×{weight}, {seconds} s, ×{perfect}", new[] { Token("weight", 1.2f), Token("seconds", 1.5f), Token("perfect", 3f) }));
        }

        [Fact]
        public void AMissingTokenStaysVisible() => Assert.Equal("Weigh {weight}", Loc.Fill("Weigh {weight}", new KeyValuePair<string, object>[0]));

        [Fact]
        public void NumbersFollowTheLanguage()
        {
            var before = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            try
            {
                Assert.Equal("1,5 s", Loc.Fill("{s} s", new[] { Token("s", 1.5f) }));
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        [Fact]
        public void TokensInFindsThem() => Assert.Equal(new[] { "a", "b" }, Loc.TokensIn("x {a} y {b}").ToArray());

        [Fact]
        public void QuotedCellsKeepCommasAndQuotes()
        {
            var rows = Loc.ParseCsv("k,c,\"Slow, then \"\"fast\"\"\",\r\nk2,,plain,\n");
            Assert.Equal("Slow, then \"fast\"", rows[0][2]);
            Assert.Equal("plain", rows[1][2]);
        }
    }
}
