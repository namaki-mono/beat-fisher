using System;
using System.Collections.Generic;
using System.Linq;
using BeatFisher.Content;
using Newtonsoft.Json.Linq;

namespace BeatFisher.Minigame.Perks
{
    /// <summary>Every fight perk by its name in rods.json. A new perk is one more line here.</summary>
    internal static class BarPerks
    {
        private static readonly Dictionary<string, Type> Types = new Dictionary<string, Type>
        {
            ["combo"] = typeof(ComboPerk),
            ["magnet"] = typeof(MagnetPerk),
            ["glass"] = typeof(GlassPerk),
        };

        /// <summary>Builds a perk from its rods.json entry (numbers it leaves out keep the perk's defaults), or null with an error.</summary>
        public static BarPerk Create(JObject entry, string rodId, List<string> errors)
        {
            string type = (string)entry["type"];
            if (type == null || !Types.TryGetValue(type, out var perkType))
            {
                errors.Add($"rods.json: rod \"{rodId}\" has an unknown perk \"{type}\" (there are: {string.Join(", ", Types.Keys)}).");
                return null;
            }
            var perk = (BarPerk)entry.ToObject(perkType, StrictJson.Serializer(errors, "rods.json"));
            return perk;
        }

        /// <summary>The checks on a rod's list of perks.</summary>
        public static IEnumerable<string> Problems(IReadOnlyList<BarPerk> perks)
        {
            foreach (var problem in perks.SelectMany(p => p.Problems())) yield return problem;
            foreach (var type in perks.GroupBy(p => p.Type).Where(g => g.Count() > 1))
                yield return $"it has the perk \"{type.Key}\" twice.";
            foreach (var part in perks.Where(p => p.Part != BarPart.None).GroupBy(p => p.Part).Where(g => g.Count() > 1))
                yield return $"its perks {string.Join(" and ", part.Select(p => p.Type))} both use the bar's {part.Key.ToString().ToLowerInvariant()}, so their looks would clash.";
        }
    }
}
