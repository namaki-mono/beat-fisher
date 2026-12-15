using System;
using System.Collections.Generic;
using System.Linq;
using BeatFisher.Fish;

namespace BeatFisher.Content
{
    /// <summary>
    /// The checks across content files, so a typo gets a clear message instead of quietly looking like working content.
    /// The tests run these on the embedded files, so what ships always passes; Developer Mode runs them on overrides.
    /// </summary>
    internal static class ContentValidator
    {
        /// <summary>Every id the ladder has to place, given these rods and baits.</summary>
        public static HashSet<string> KnownIds(IEnumerable<RodType> rods, IEnumerable<Bait> baits)
        {
            var ids = new HashSet<string>(rods.Where(r => !r.Retired).Select(r => r.UnlockId));
            ids.UnionWith(baits.Where(b => !b.Retired).Select(b => b.UnlockId));
            ids.UnionWith(Unlockables.Fixed.Select(u => u.UnlockId));
            return ids;
        }

        public static void CheckLadder(Ladder ladder, List<string> errors, HashSet<string> known = null)
        {
            known = known ?? new HashSet<string>(Unlockables.All.Select(u => u.UnlockId));
            var listed = new HashSet<string>(ladder.Entries.Select(e => e.id));
            foreach (string id in listed.Where(id => !known.Contains(id)))
                errors.Add($"ladder.json: there's nothing called \"{id}\" on offer. Ids look like rod:twig, bait:classic, look:line, skin:crate or decor:duck.");
            foreach (string id in known.Where(id => !listed.Contains(id)))
                errors.Add($"ladder.json: \"{id}\" isn't on the ladder, so it could never be unlocked. Add it to a level.");
        }

        /// <summary>Unique ids, text for everything shown, and tokens that the item can fill in.</summary>
        /// <param name="textOf">The English for a key, or null if it has none.</param>
        public static void CheckCatalogs(IReadOnlyList<RodType> rods, IReadOnlyList<Bait> baits, Func<string, string> textOf, List<string> errors)
        {
            bool hasText(string key) => textOf(key) != null;

            CheckIds("rods.json", rods.Select(r => r.Id).Concat(rods.SelectMany(r => r.Aliases)), errors);
            CheckIds("baits.json", baits.Select(b => b.Id).Concat(baits.SelectMany(b => b.Aliases)), errors);
            if (rods.All(r => r.Retired)) errors.Add("rods.json: there has to be at least one rod on offer.");
            if (baits.All(b => b.Retired)) errors.Add("baits.json: there has to be at least one bait on offer.");

            foreach (var rod in rods)
            {
                CheckText("rod", rod.Id, rod.NameKey, hasText, errors);
                CheckText("rod", rod.Id, rod.DescriptionKey, hasText, errors);
                string description = textOf(rod.DescriptionKey);
                if (description == null) continue;
                var tokens = rod.Tokens();
                foreach (string token in Loc.TokensIn(description).Where(t => !tokens.ContainsKey(t)))
                    errors.Add($"strings.csv: rod \"{rod.Id}\"'s description uses {{{token}}}, but the rod has no such number (it has: {string.Join(", ", tokens.Keys)}).");
            }
            foreach (var bait in baits)
            {
                CheckText("bait", bait.Id, bait.NameKey, hasText, errors);
                CheckText("bait", bait.Id, bait.DescriptionKey, hasText, errors);
            }
        }

        private static void CheckIds(string file, IEnumerable<string> ids, List<string> errors)
        {
            foreach (var id in ids.GroupBy(i => i).Where(g => g.Count() > 1))
                errors.Add($"{file}: the id \"{id.Key}\" is used twice.");
        }

        private static void CheckText(string kind, string id, string key, Func<string, bool> hasText, List<string> errors)
        {
            if (!hasText(key)) errors.Add($"strings.csv: {kind} \"{id}\" has no text: add a row for {key}.");
        }
    }
}
