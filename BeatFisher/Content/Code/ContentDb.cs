using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BeatFisher.Fish;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BeatFisher.Content
{
    /// <summary>
    /// The rods and baits in force, from Content/rods.json and baits.json. A snapshot: a reload builds a new one and swaps it in whole.
    /// <see cref="TryApply"/> checks everything first, so a bad override changes nothing at all.
    /// </summary>
    internal sealed class ContentDb
    {
        private static ContentDb _current;

        public static ContentDb Current => _current ?? (_current = LoadEmbedded());

        /// <summary>The rods on offer, in the order pickers list them (retired ones aren't here).</summary>
        public IReadOnlyList<RodType> Rods { get; }
        /// <summary>The baits on offer, in the order pickers list them (retired ones aren't here).</summary>
        public IReadOnlyList<Bait> Baits { get; }

        private readonly List<RodType> _allRods;
        private readonly List<Bait> _allBaits;

        private ContentDb(List<RodType> rods, List<Bait> baits)
        {
            _allRods = rods;
            _allBaits = baits;
            Rods = rods.Where(r => !r.Retired).ToList();
            Baits = baits.Where(b => !b.Retired).ToList();
        }

        /// <summary>A rod by a saved id, retired or under an old id, or null.</summary>
        public RodType FindRod(string id) => _allRods.FirstOrDefault(r => r.Id == id) ?? _allRods.FirstOrDefault(r => r.Aliases.Contains(id));

        /// <summary>A bait by a saved id, retired or under an old id, or null.</summary>
        public Bait FindBait(string id) => _allBaits.FirstOrDefault(b => b.Id == id) ?? _allBaits.FirstOrDefault(b => b.Aliases.Contains(id));

        /// <summary>
        /// Puts the embedded content in force with these overrides merged over it (null for no override of that file), all of it or
        /// none of it. Rods and baits merge by id: a new id adds one, and a known id changes only what the entry lists.
        /// </summary>
        public static bool TryApply(string balance, string rods, string baits, string ladder, string strings, out List<string> errors)
        {
            errors = new List<string>();

            var tuning = Tuning.Parse(Tuning.EmbeddedJson(), balance, out var tuningErrors);
            errors.AddRange(tuningErrors.Select(e => "balance.json: " + e));

            Dictionary<string, string> overlay = null;
            if (strings != null) overlay = Loc.EnglishOf(Loc.ParseCsv(strings));

            var db = Parse(rods, baits, errors);
            var newLadder = Ladder.Parse(Ladder.EmbeddedJson(), ladder, errors);
            if (db != null) ContentValidator.CheckCatalogs(db._allRods, db._allBaits, key => overlay != null && overlay.TryGetValue(key, out string text) ? text : Loc.SheetText(key), errors);
            if (db != null && newLadder != null) ContentValidator.CheckLadder(newLadder, errors, ContentValidator.KnownIds(db.Rods, db.Baits));
            if (errors.Count > 0) return false;

            Tuning.Apply(tuning);
            _current = db;
            Ladder.Set(newLadder);
            Loc.SetOverlay(overlay);
            return true;
        }

        private static ContentDb LoadEmbedded()
        {
            var errors = new List<string>();
            var db = Parse(null, null, errors);
            if (db == null || errors.Count > 0) throw new InvalidOperationException("The embedded content is invalid: " + string.Join("; ", errors));
            return db;
        }

        private static ContentDb Parse(string rodsOverride, string baitsOverride, List<string> errors)
        {
            var rods = Entries<RodData>("rods", rodsOverride, errors).Select(d => RodType.Create(d, errors)).ToList();
            var baits = Entries<BaitData>("baits", baitsOverride, errors).Select(d => Bait.Create(d, errors)).ToList();
            return errors.Count == 0 ? new ContentDb(rods, baits) : null;
        }

        /// <summary>A file's entries, with the override's merged in by id.</summary>
        private static List<T> Entries<T>(string name, string overrideJson, List<string> errors) where T : class
        {
            string file = name + ".json";
            try
            {
                var merged = (JArray)JObject.Parse(Embedded(file))[name];
                if (overrideJson != null)
                {
                    var overrideRoot = JObject.Parse(overrideJson);
                    if (!(overrideRoot[name] is JArray entries))
                    {
                        errors.Add($"{file}: it needs a \"{name}\" list.");
                        return new List<T>();
                    }
                    foreach (var entry in entries.Cast<JObject>())
                    {
                        string id = (string)entry["id"];
                        var known = merged.Cast<JObject>().FirstOrDefault(e => (string)e["id"] == id);
                        if (known != null) known.Merge(entry, new JsonMergeSettings { MergeArrayHandling = MergeArrayHandling.Replace });
                        else merged.Add(entry);
                    }
                }
                var serializer = StrictJson.Serializer(errors, file);
                return merged.Select(e => e.ToObject<T>(serializer)).Where(e => e != null).ToList();
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidCastException)
            {
                errors.Add($"{file}: {ex.Message}");
                return new List<T>();
            }
        }

        private static string Embedded(string file)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("BeatFisher.Content." + file))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }
    }

    /// <summary>Colors in content files: "#RRGGBB".</summary>
    internal static class ContentColor
    {
        private static readonly Regex Hex = new Regex("^#[0-9A-Fa-f]{6}$");

        public static bool IsValid(string hex) => hex != null && Hex.IsMatch(hex);

        public static Color Parse(string hex)
        {
            int rgb = Convert.ToInt32(hex.Substring(1), 16);
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
        }
    }

    /// <summary>Ids in content files. "pack:item" is reserved for content packs, should they ever exist, so bare ids always mean the base game.</summary>
    internal static class ContentId
    {
        private static readonly Regex Valid = new Regex("^[a-z0-9_-]+$");

        public static bool IsValid(string id) => id != null && Valid.IsMatch(id);
    }
}
