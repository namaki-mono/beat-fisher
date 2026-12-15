using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace BeatFisher.Content
{
    /// <summary>
    /// Player-facing text by key, from Content/strings.csv. In game the words come through the game's own localization
    /// (<see cref="External"/>), which picks the language and falls back to English. Text can carry named tokens,
    /// "Fish weigh ×{weight}.", so numbers come from the data instead of being written into sentences.
    /// A token with no value stays visible rather than failing; the content tests catch those.
    /// Unity-free so tests and tools read the same sheet.
    /// </summary>
    internal static class Loc
    {
        private const string Resource = "BeatFisher.Content.strings.csv";
        /// <summary>Key, comment, then English and the game's other 27 languages. Rows need them all for the game's debug languages to line up.</summary>
        public const int SheetColumns = 30;

        private static Dictionary<string, string> _sheet;
        private static Dictionary<string, string> _overlay = new Dictionary<string, string>();

        /// <summary>The game's localization: the text for a key in the player's language, or null if it doesn't have the key.</summary>
        public static Func<string, string> External { get; set; }

        /// <summary>The culture numbers and dates are written in. In game that's the game's language: Polyglot sets it.</summary>
        public static CultureInfo Culture => CultureInfo.CurrentCulture;

        private static Dictionary<string, string> Sheet => _sheet ?? (_sheet = EnglishOf(ParseCsv(EmbeddedSheet())));

        /// <summary>Whether a key has text, without asking the game (so this works before the game has loaded its sheets).</summary>
        public static bool Has(string key) => _overlay.ContainsKey(key) || Sheet.ContainsKey(key);

        /// <summary>The embedded sheet's English for a key, or null if it has none.</summary>
        public static string SheetText(string key) => Sheet.TryGetValue(key, out string text) ? text : null;

        public static string Get(string key)
        {
            if (_overlay.TryGetValue(key, out string text)) return text;
            text = External?.Invoke(key);
            if (text != null) return text;
            return Sheet.TryGetValue(key, out text) ? text : key;
        }

        public static string Get(string key, IEnumerable<KeyValuePair<string, object>> tokens) => Fill(Get(key), tokens);

        /// <summary>Text with its {tokens} filled: <c>Loc.Get("BF_POP_XP", ("xp", 12))</c>.</summary>
        public static string Get(string key, params (string name, object value)[] tokens)
        {
            string text = Get(key);
            foreach (var (name, value) in tokens)
                text = text.Replace("{" + name + "}", Format(value));
            return text;
        }

        /// <summary>
        /// Text for a count: the key plus _ONE for exactly 1, _OTHER otherwise, with {n} filled. Languages without
        /// plurals repeat the same text in both rows.
        /// </summary>
        public static string Count(string keyBase, int n, params (string name, object value)[] tokens)
        {
            var all = new (string, object)[tokens.Length + 1];
            all[0] = ("n", n);
            tokens.CopyTo(all, 1);
            return Get(keyBase + (n == 1 ? "_ONE" : "_OTHER"), all);
        }

        /// <summary>A date in the game's language, its format from a key (BF_FMT_DATE_SHORT is "MMM d").</summary>
        public static string Date(DateTime date, string formatKey) => date.ToString(Get(formatKey), Culture);

        /// <summary>A weight with one decimal: "12.3 kg".</summary>
        public static string Kg(float kg) => Get("BF_FMT_KG", ("kg", kg.ToString("F1", Culture)));

        /// <summary>A number in the game's language, the way tokens show it.</summary>
        public static string Number(object value) => Format(value);

        /// <summary>Puts values in place of their {tokens}.</summary>
        public static string Fill(string text, IEnumerable<KeyValuePair<string, object>> tokens)
        {
            foreach (var token in tokens)
                text = text.Replace("{" + token.Key + "}", Format(token.Value));
            return text;
        }

        /// <summary>The {tokens} a text uses.</summary>
        public static IEnumerable<string> TokensIn(string text)
        {
            int start = 0;
            while ((start = text.IndexOf('{', start)) >= 0)
            {
                int end = text.IndexOf('}', start);
                if (end < 0) yield break;
                yield return text.Substring(start + 1, end - start - 1);
                start = end + 1;
            }
        }

        /// <summary>Developer Mode's extra text (key to English), which wins over everything; empty for none.</summary>
        public static void SetOverlay(Dictionary<string, string> overlay) => _overlay = overlay ?? new Dictionary<string, string>();

        public static Dictionary<string, string> EnglishOf(List<List<string>> rows)
        {
            var english = new Dictionary<string, string>();
            foreach (var row in rows)
                if (row.Count > 2 && row[0] != "Polyglot" && row[0].Length > 0) english[row[0]] = row[2];
            return english;
        }

        public static string EmbeddedSheet()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        /// <summary>Reads CSV rows: commas separate cells, and a cell in double quotes can hold commas and "" for a quote.</summary>
        public static List<List<string>> ParseCsv(string csv)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < csv.Length; i++)
            {
                char c = csv[i];
                if (quoted)
                {
                    if (c != '"') cell.Append(c);
                    else if (i + 1 < csv.Length && csv[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = false;
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\n')
                {
                    row.Add(cell.ToString());
                    cell.Clear();
                    rows.Add(row);
                    row = new List<string>();
                }
                else if (c != '\r') cell.Append(c);
            }
            if (cell.Length > 0 || row.Count > 0)
            {
                row.Add(cell.ToString());
                rows.Add(row);
            }
            return rows;
        }

        private static string Format(object value) =>
            value is float f ? f.ToString("0.##", Culture)
            : value is IFormattable formattable ? formattable.ToString(null, Culture)
            : value?.ToString() ?? "";
    }
}
