using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BeatFisher.Content;
using BeatFisher.Data;
using BeatFisher.Fish;
using BeatFisher.Minigame;
using Xunit;

namespace BeatFisher.Tests
{
    /// <summary>
    /// Keeps player text in strings.csv: every key the code and views name has a row, every row is used, tokens match
    /// their call sites, and views carry no plain text outside the Developer Mode tabs.
    /// </summary>
    public class LocCoverageTests
    {
        private static string ModDir([CallerFilePath] string caller = "") =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(caller), "..", "..", "BeatFisher"));

        private static IEnumerable<string> Sources(string pattern) =>
            Directory.EnumerateFiles(ModDir(), pattern, SearchOption.AllDirectories)
                .Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                         && !p.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));

        private static readonly Dictionary<string, string> English =
            Loc.EnglishOf(Loc.ParseCsv(Loc.EmbeddedSheet()));

        // A key in quotes: whole ("BF_UI_KEEP") or the start of a built one ("BF_TRAIT_" + name, $"BF_TITLE_{level}")
        private static readonly Regex CodeKey = new Regex("\\$?\"(BF_[A-Z0-9_]+)(\"|\\{)");
        private static readonly Regex ViewKey = new Regex("-key='(BF_[A-Z0-9_]+)'");

        private static (HashSet<string> keys, HashSet<string> prefixes) KeysInSource()
        {
            var keys = new HashSet<string>();
            var prefixes = new HashSet<string>();
            foreach (var file in Sources("*.cs"))
                foreach (Match m in CodeKey.Matches(File.ReadAllText(file)))
                {
                    string key = m.Groups[1].Value;
                    if (m.Groups[2].Value == "{" || key.EndsWith("_")) prefixes.Add(key);
                    else keys.Add(key);
                }
            foreach (var file in Sources("*.bsml"))
                foreach (Match m in ViewKey.Matches(File.ReadAllText(file)))
                    keys.Add(m.Groups[1].Value);
            return (keys, prefixes);
        }

        private static bool HasText(string key) =>
            English.ContainsKey(key) || (English.ContainsKey(key + "_ONE") && English.ContainsKey(key + "_OTHER"));

        [Fact]
        public void EveryKeyInTheCodeAndViewsHasARow()
        {
            var (keys, prefixes) = KeysInSource();
            // The scan really reads the mod's source, and no bare "BF_" makes every row look used
            Assert.True(keys.Count > 150, $"Found only {keys.Count} keys under {ModDir()}");
            Assert.DoesNotContain("BF_", prefixes);
            var missing = keys.Where(k => !HasText(k)).OrderBy(k => k).ToList();
            Assert.True(missing.Count == 0, "No row in strings.csv for: " + string.Join(", ", missing));
        }

        [Fact]
        public void EveryRowIsUsed()
        {
            var (keys, prefixes) = KeysInSource();
            bool Used(string key) =>
                keys.Contains(key) || prefixes.Any(key.StartsWith)
                || ((key.EndsWith("_ONE") || key.EndsWith("_OTHER")) && keys.Contains(key.Substring(0, key.LastIndexOf('_'))));
            var unused = English.Keys.Where(k => !Used(k)).OrderBy(k => k).ToList();
            Assert.True(unused.Count == 0, "Rows nothing uses: " + string.Join(", ", unused));
        }

        // Loc.Get("KEY", ("token", ...), ...) and Loc.Count("KEY", n, ...): the names passed, up to the next Loc call on the line
        private static readonly Regex Call = new Regex("Loc\\.(Get|Count)\\(\"(BF_[A-Z0-9_]+)\"([^\\n]*)");
        private static readonly Regex TokenName = new Regex("\\(\"([a-zA-Z]+)\",");

        [Fact]
        public void CallSitesPassTheTokensTheirTextUses()
        {
            var problems = new List<string>();
            foreach (var file in Sources("*.cs"))
                foreach (Match m in Call.Matches(File.ReadAllText(file)))
                {
                    string key = m.Groups[2].Value;
                    string rest = m.Groups[3].Value;
                    int next = rest.IndexOf("Loc.", StringComparison.Ordinal);
                    if (next >= 0) rest = rest.Substring(0, next);
                    var passed = new HashSet<string>(TokenName.Matches(rest).Select(t => t.Groups[1].Value));
                    var texts = m.Groups[1].Value == "Count" ? new[] { key + "_ONE", key + "_OTHER" } : new[] { key };
                    if (m.Groups[1].Value == "Count") passed.Add("n");
                    foreach (string textKey in texts.Where(English.ContainsKey))
                    {
                        var used = new HashSet<string>(Loc.TokensIn(English[textKey]));
                        if (!used.SetEquals(passed))
                            problems.Add($"{Path.GetFileName(file)}: {textKey} uses {{{string.Join(", ", used)}}} but gets {{{string.Join(", ", passed)}}}");
                    }
                }
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        // A literal attribute with a letter in it; ~bound values and glyphs (← → ■) are fine
        private static readonly Regex PlainText = new Regex("\\s(text|hover-hint|tab-name)='([^~'][^']*)'");

        [Fact]
        public void ViewsHaveNoPlainTextOutsideTheDeveloperTabs()
        {
            var problems = new List<string>();
            foreach (var file in Sources("*.bsml"))
            {
                string view = File.ReadAllText(file);
                // The Rod tab (Free Play) and the Developer tab only show with Developer Mode, and stay English
                int devTabs = view.IndexOf("id='rod-tab'", StringComparison.Ordinal);
                if (devTabs >= 0) view = view.Substring(0, devTabs);
                foreach (Match m in PlainText.Matches(view))
                    if (m.Groups[2].Value.Any(char.IsLetter))
                        problems.Add($"{Path.GetFileName(file)}: {m.Value.Trim()}");
            }
            Assert.True(problems.Count == 0, "Use text-key, hover-hint-key or tab-name-key:\n" + string.Join("\n", problems));
        }

        private static void AssertText(string text, string what)
        {
            Assert.False(string.IsNullOrEmpty(text), $"{what} has no text");
            Assert.False(text.StartsWith("BF_"), $"{what} shows its key {text}");
            Assert.DoesNotContain("{", text);
        }

        [Fact]
        public void BuiltKeysAllHaveText()
        {
            foreach (var trait in FishTraits.All.Where(t => t != FishTrait.None)) AssertText(FishTraits.Name(trait), $"trait {trait}");
            foreach (var stat in RodStats.All)
            {
                AssertText(RodStats.Name(stat), $"rod stat {stat}");
                AssertText(RodStats.Hint(stat), $"rod stat {stat}'s hint");
            }
            foreach (var family in Species.Families)
            {
                AssertText(family.StyleName, $"family {family.StyleTag}'s style");
                AssertText(family.BaseFish, $"family {family.StyleTag}'s fish");
                AssertText(family.Label, $"family {family.StyleTag}'s label");
            }
            foreach (var genre in Species.Genres)
            {
                AssertText(genre.Name, $"genre {genre.Tag}");
                AssertText(genre.Adjective, $"genre {genre.Tag}'s adjective");
            }
            foreach (var variant in Species.Variants)
            {
                AssertText(variant.Name, "a variant");
                AssertText(variant.Hint, $"{variant.Name}'s hint");
            }
            foreach (var slot in Cosmetics.Slots)
            {
                AssertText(Cosmetics.SlotName(slot), $"slot {slot}");
                AssertText(Cosmetics.UnlockName(slot), $"slot {slot}'s unlock");
            }
            foreach (var look in Cosmetics.Looks) AssertText(Cosmetics.LookName(look), $"look {look}");
            foreach (var skin in Skin.All) AssertText(skin.Name, $"skin {skin.Id}");
            foreach (SkinKind kind in Enum.GetValues(typeof(SkinKind))) AssertText(Skin.KindName(kind), $"skin kind {kind}");
            foreach (var decoration in Decoration.All) AssertText(decoration.Name, $"decoration {decoration.Id}");
            foreach (DecorSpot spot in Enum.GetValues(typeof(DecorSpot))) AssertText(Decoration.SpotName(spot), $"spot {spot}");
            foreach (UnlockKind kind in Enum.GetValues(typeof(UnlockKind))) AssertText(Unlockables.Word(kind), $"unlock kind {kind}");
            for (int level = 1; level <= 30; level++) AssertText(XpRules.TitleFor(level), $"level {level}'s title");
            foreach (var milestone in Milestone.All)
            {
                AssertText(milestone.Banner, $"milestone {milestone.Id}");
                AssertText(milestone.Label(3), $"milestone {milestone.Id}'s label");
            }
            // Built in Unity-side code (SettingsViewController, MapInfoText)
            foreach (CatchDifficulty difficulty in Enum.GetValues(typeof(CatchDifficulty)))
                Assert.True(English.ContainsKey("BF_SET_DIFFICULTY_" + difficulty.ToString().ToUpperInvariant()), $"difficulty {difficulty}");
            foreach (string input in new[] { "TILT", "TRIGGER" }) Assert.True(English.ContainsKey("BF_SET_INPUT_" + input));
            foreach (string diff in new[] { "EASY", "NORMAL", "HARD", "EXPERT", "EXPERTPLUS" }) Assert.True(English.ContainsKey("BF_FMT_DIFF_" + diff));
        }

        [Fact]
        public void CountsPickTheirForm()
        {
            Assert.Equal("1 fish", Loc.Count("BF_JOURNAL_FISH", 1));
            Assert.Equal("+2 more modes", Loc.Count("BF_MAPINFO_MORE_MODES", 2));
            Assert.Equal("+1 more mode", Loc.Count("BF_MAPINFO_MORE_MODES", 1));
        }
    }
}
