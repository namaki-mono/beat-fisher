using System.Collections.Generic;
using System.Linq;
using BeatFisher.BeatSaver;
using BeatFisher.Content;

namespace BeatFisher.Fish
{
    /// <summary>
    /// A species: one BeatSaver style tag (how the map plays), or Wild for maps without one. Its words are in strings.csv
    /// as BF_STYLE_(TAG) and BF_FISH_(TAG), the tag in capitals with _ for -, or WILD.
    /// </summary>
    internal class FishFamily
    {
        public string StyleTag { get; }
        /// <summary>The key part for its words: "DANCE_STYLE", or "WILD".</summary>
        public string TextId => Species.TextId(StyleTag ?? "wild");
        /// <summary>The style as shown in hints ("Accuracy").</summary>
        public string StyleName => Loc.Get("BF_STYLE_" + TextId);
        public string BaseFish => Loc.Get("BF_FISH_" + TextId);
        /// <summary>Rough share of pond maps with this tag; the rarest tag names a fish.</summary>
        public int Commonness { get; }
        /// <summary>How its fish fight; null picks by BPM (Wild).</summary>
        public FishMotion? Motion { get; }
        /// <summary>Traits its fish roll more often.</summary>
        public FishTrait[] Favorites { get; }
        public List<FishVariant> Variants { get; } = new List<FishVariant>();

        public FishFamily(string styleTag, int commonness, FishMotion? motion, params FishTrait[] favorites)
        {
            StyleTag = styleTag;
            Commonness = commonness;
            Motion = motion;
            Favorites = favorites;
        }

        public string Label => StyleTag == null
            ? Loc.Get("BF_SPECIES_WILD_LABEL", ("fish", BaseFish))
            : Loc.Get("BF_SPECIES_LABEL", ("fish", BaseFish), ("style", StyleName));
    }

    /// <summary>A BeatSaver genre tag and the adjective it gives a fish (BF_GENRE_(TAG) and BF_GENRE_(TAG)_ADJ in strings.csv).</summary>
    internal class FishGenre
    {
        public string Tag { get; }
        public string Name => Loc.Get("BF_GENRE_" + Species.TextId(Tag));
        public string Adjective => Loc.Get(AdjectiveKey);
        public string AdjectiveKey => "BF_GENRE_" + Species.TextId(Tag) + "_ADJ";
        public int Commonness { get; }

        public FishGenre(string tag, int commonness)
        {
            Tag = tag;
            Commonness = commonness;
        }
    }

    /// <summary>One collectable entry: a family flavored by a genre ("Wobbly Sailfish"), or its Common form.</summary>
    internal class FishVariant
    {
        public FishFamily Family { get; }
        /// <summary>Null for the Common form (no genre tag).</summary>
        public FishGenre Genre { get; }
        /// <summary>1–4 for the untagged oddballs (Wild without a genre), else 0.</summary>
        private readonly int _untaggedTier;

        public string Name => _untaggedTier > 0 ? Loc.Get($"BF_FISH_UNTAGGED_{_untaggedTier}")
            : Genre == null ? Loc.Get("BF_SPECIES_VANILLA", ("fish", Family.BaseFish))
            : Loc.Get("BF_SPECIES_NAME", ("adjective", Genre.Adjective), ("fish", Family.BaseFish));

        /// <summary>What an undiscovered variant shows instead of its name.</summary>
        public string Hint => _untaggedTier > 0 ? Loc.Get($"BF_SPECIES_UNTAGGED_HINT_{_untaggedTier}")
            : Genre == null ? Loc.Get("BF_SPECIES_NO_GENRE")
            : Genre.Name;

        public FishVariant(FishFamily family, FishGenre genre, int untaggedTier = 0)
        {
            Family = family;
            Genre = genre;
            _untaggedTier = untaggedTier;
        }
    }

    /// <summary>
    /// The collection log's tables. A map's style tag picks its family and its genre tag flavors the name; a map
    /// with two of either is one fish, from its rarest style and rarest genre. Fully untagged
    /// maps (about 40% of the pond) split by NPS into the lake's own oddballs so the everyday catch still varies. Worked out from the
    /// saved tags and NPS whenever needed, so the tables can change without touching the catch history.
    /// </summary>
    internal static class Species
    {
        // Commonness = times seen in a 600-map sample of the default pond; then how they fight and their favorite traits
        public static readonly IReadOnlyList<FishFamily> Families = new[]
        {
            new FishFamily("accuracy", 40, FishMotion.Smooth, FishTrait.Teleporting, FishTrait.Chameleon),
            new FishFamily("balanced", 136, FishMotion.Mixed, FishTrait.Spinny),
            new FishFamily("challenge", 7, FishMotion.Mixed, FishTrait.Spinny),
            new FishFamily("dance-style", 64, FishMotion.Smooth, FishTrait.Dancer),
            new FishFamily("fitness", 10, FishMotion.Smooth, FishTrait.Chonky),
            new FishFamily("poodle", 5, FishMotion.Smooth, FishTrait.Dancer),
            new FishFamily("speed", 21, FishMotion.Dart, FishTrait.Spinny),
            new FishFamily("tech", 69, FishMotion.Dart, FishTrait.Teleporting),
            new FishFamily(null, 1000, null),
        };

        public static FishFamily Wild => Families[Families.Count - 1];

        public static readonly IReadOnlyList<FishGenre> Genres = new[]
        {
            new FishGenre("alternative", 17),
            new FishGenre("ambient", 5),
            new FishGenre("anime", 37),
            new FishGenre("classical-orchestral", 2),
            new FishGenre("comedy-meme", 11),
            new FishGenre("dance", 31),
            new FishGenre("drum-and-bass", 9),
            new FishGenre("dubstep", 21),
            new FishGenre("electronic", 78),
            new FishGenre("folk-acoustic", 4),
            new FishGenre("funk-disco", 5),
            new FishGenre("hardcore", 11),
            new FishGenre("hip-hop-rap", 12),
            new FishGenre("holiday", 2),
            new FishGenre("house", 12),
            new FishGenre("indie", 12),
            new FishGenre("instrumental", 3),
            new FishGenre("j-pop", 41),
            new FishGenre("j-rock", 9),
            new FishGenre("jazz", 4),
            new FishGenre("k-pop", 15),
            new FishGenre("kids-family", 3),
            new FishGenre("metal", 19),
            new FishGenre("nightcore", 2),
            new FishGenre("pop", 50),
            new FishGenre("punk", 2),
            new FishGenre("rb", 3),
            new FishGenre("rock", 23),
            new FishGenre("soul", 3),
            new FishGenre("speedcore", 6),
            new FishGenre("swing", 1),
            new FishGenre("techno", 3),
            new FishGenre("trance", 1),
            new FishGenre("tv-movie-soundtrack", 14),
            new FishGenre("video-game-soundtrack", 33),
            new FishGenre("vocaloid", 10),
        };

        /// <summary>Fully untagged maps: the lake's own oddballs by highest NPS, upper bound of each tier but the last.</summary>
        private static readonly float[] UntaggedCeilings = { 5f, 7f, 9f };


        private static readonly Dictionary<(FishFamily, FishGenre), FishVariant> ByPair = new Dictionary<(FishFamily, FishGenre), FishVariant>();
        private static readonly List<FishVariant> UntaggedTiers = new List<FishVariant>();

        public static readonly IReadOnlyList<FishVariant> Variants;

        static Species()
        {
            var all = new List<FishVariant>();
            foreach (var family in Families)
            {
                if (family == Wild)
                {
                    for (int tier = 1; tier <= UntaggedCeilings.Length + 1; tier++)
                        UntaggedTiers.Add(Add(family, null, tier));
                }
                else
                {
                    ByPair[(family, null)] = Add(family, null);
                }
                // In the English adjectives' order, so the journal's order doesn't change with the language
                foreach (var genre in Genres.OrderBy(g => Loc.SheetText(g.AdjectiveKey), System.StringComparer.InvariantCulture))
                    ByPair[(family, genre)] = Add(family, genre);
            }
            Variants = all;

            FishVariant Add(FishFamily family, FishGenre genre, int untaggedTier = 0)
            {
                var variant = new FishVariant(family, genre, untaggedTier);
                family.Variants.Add(variant);
                all.Add(variant);
                return variant;
            }
        }

        /// <summary>
        /// The one variant a map with these tags and highest NPS counts as: its rarest style tag's family flavored
        /// by its rarest genre tag. Null when either is unknown (catches from before species).
        /// </summary>
        public static FishVariant Classify(IList<string> tags, float? maxNps)
        {
            if (tags == null || maxNps == null) return null;
            var family = Families.Where(f => f.StyleTag != null && tags.Contains(f.StyleTag)).OrderBy(f => f.Commonness).FirstOrDefault() ?? Wild;
            var genre = Genres.Where(g => tags.Contains(g.Tag)).OrderBy(g => g.Commonness).FirstOrDefault();
            return Variant(family, genre, maxNps.Value);
        }

        public static FishVariant Classify(MapDetail map, MapVersion version) => Classify(map.Tags ?? new List<string>(), MaxNps(version));

        private static FishVariant Variant(FishFamily family, FishGenre genre, float maxNps)
        {
            if (family != Wild || genre != null) return ByPair[(family, genre)];
            int tier = 0;
            while (tier < UntaggedCeilings.Length && maxNps >= UntaggedCeilings[tier]) tier++;
            return UntaggedTiers[tier];
        }

        /// <summary>The key part for a tag's words: "drum-and-bass" is DRUM_AND_BASS.</summary>
        public static string TextId(string tag) => tag.ToUpperInvariant().Replace('-', '_');

        /// <summary>Highest NPS among the Standard difficulties (any characteristic if there are none).</summary>
        public static float MaxNps(MapVersion version)
        {
            if (version?.KnownMaxNps != null) return version.KnownMaxNps.Value;
            var diffs = version?.StandardDiffs() ?? new List<MapDifficulty>();
            return diffs.Count > 0 ? diffs.Max(d => d.Nps) : 3f;
        }
    }
}
