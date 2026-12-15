using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BeatFisher.Fish;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

#pragma warning disable CS0649 // the data class is filled in from JSON
namespace BeatFisher.Content
{
    /// <summary>What unlocks when, from Content/ladder.json.</summary>
    internal sealed class Ladder
    {
        private const string Resource = "BeatFisher.Content.ladder.json";

        private static Ladder _current;
        public static Ladder Current => _current ?? (_current = Embedded());

        private readonly Dictionary<string, Unlock> _unlocks = new Dictionary<string, Unlock>();
        private readonly List<(string id, Unlock unlock)> _entries = new List<(string, Unlock)>();

        /// <summary>Every entry: starters, then levels in order, then milestones. Within a level, as the file lists them.</summary>
        public IReadOnlyList<(string id, Unlock unlock)> Entries => _entries;

        /// <summary>Anything the ladder doesn't list counts as a starter (the validator doesn't let that ship).</summary>
        public Unlock For(string unlockId) => _unlocks.TryGetValue(unlockId, out var unlock) ? unlock : Unlock.Starter;

        public static void Set(Ladder ladder) => _current = ladder;

        /// <summary>
        /// Reads the file, with the override's levels and milestones replacing those it lists. Malformed files and
        /// unknown milestones are errors; <see cref="ContentValidator"/> checks it against the catalogs.
        /// </summary>
        public static Ladder Parse(string json, string overrideJson, List<string> errors)
        {
            try
            {
                var merged = JObject.Parse(json);
                if (overrideJson != null)
                    merged.Merge(JObject.Parse(overrideJson), new JsonMergeSettings { MergeArrayHandling = MergeArrayHandling.Replace });
                var data = merged.ToObject<LadderData>(StrictJson.Serializer(errors, "ladder.json"));
                if (data == null) return null;

                var ladder = new Ladder();
                foreach (string id in data.Starters ?? new List<string>()) ladder.Add(id, Unlock.Starter, errors);
                foreach (var level in (data.Levels ?? new Dictionary<string, List<string>>()).OrderBy(l => int.TryParse(l.Key, out int n) ? n : int.MaxValue))
                {
                    if (!int.TryParse(level.Key, out int number) || number < 2)
                    {
                        errors.Add($"ladder.json: \"{level.Key}\" isn't a level (levels are whole numbers from 2; level 1 is the starters).");
                        continue;
                    }
                    foreach (string id in level.Value) ladder.Add(id, new Unlock(number), errors);
                }
                foreach (var goal in data.Milestones ?? new Dictionary<string, List<string>>())
                {
                    var milestone = Milestone.All.FirstOrDefault(m => m.Id == goal.Key);
                    if (milestone == null)
                    {
                        errors.Add($"ladder.json: there's no milestone \"{goal.Key}\" (there are: {string.Join(", ", Milestone.All.Select(m => m.Id))}).");
                        continue;
                    }
                    foreach (string id in goal.Value) ladder.Add(id, new Unlock(milestone), errors);
                }
                return ladder;
            }
            catch (JsonException ex)
            {
                errors.Add($"ladder.json: {ex.Message}");
                return null;
            }
        }

        private void Add(string id, Unlock unlock, List<string> errors)
        {
            if (_unlocks.ContainsKey(id))
            {
                errors.Add($"ladder.json: \"{id}\" is listed twice. Everything unlocks one way; to move an item, list its old level without it too.");
                return;
            }
            _unlocks[id] = unlock;
            _entries.Add((id, unlock));
        }

        public static string EmbeddedJson()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }

        private static Ladder Embedded()
        {
            var errors = new List<string>();
            var ladder = Parse(EmbeddedJson(), null, errors);
            if (ladder == null || errors.Count > 0) throw new InvalidOperationException(string.Join("; ", errors));
            return ladder;
        }

        private sealed class LadderData
        {
            public int SchemaVersion;
            public List<string> Starters;
            public Dictionary<string, List<string>> Levels;
            public Dictionary<string, List<string>> Milestones;
        }
    }

    /// <summary>The JSON rules all content files share: a misspelled name is an error, never a quiet default, and every error is reported at once.</summary>
    internal static class StrictJson
    {
        public static JsonSerializer Serializer(List<string> errors, string file) => JsonSerializer.Create(new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
            Error = (_, args) =>
            {
                errors.Add($"{file}: {args.ErrorContext.Error.Message}");
                args.ErrorContext.Handled = true;
            },
        });
    }
}
