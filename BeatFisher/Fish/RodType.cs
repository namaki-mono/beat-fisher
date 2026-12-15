using System.Collections.Generic;
using BeatFisher.Content;
using BeatFisher.Minigame.Perks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BeatFisher.Fish
{
    /// <summary>
    /// A fishing rod, from Content/rods.json: four stat ratings (−3 … +3, see <see cref="RodStats"/>) that Career uses (Free Play
    /// has them as sliders), what it does to fish and XP, and its fight perks. The ratings are deliberately bold so each rod plays differently.
    /// What unlocks it is in ladder.json; its words are in strings.csv as BF_ROD_(ID)_NAME and _DESC.
    /// </summary>
    internal sealed class RodType : IUnlockable
    {
        public string Id { get; }
        public string Name => Loc.Get(NameKey);
        public string Description => Loc.Get(DescriptionKey, Tokens());
        public string NameKey => $"BF_ROD_{Id.ToUpperInvariant()}_NAME";
        public string DescriptionKey => $"BF_ROD_{Id.ToUpperInvariant()}_DESC";
        /// <summary>No longer offered, kept so old catches still read right.</summary>
        public bool Retired { get; }
        public IReadOnlyList<string> Aliases { get; }

        public string UnlockId => "rod:" + Id;
        public UnlockKind Kind => UnlockKind.Rod;
        public string UnlockName => Name;
        public Color Swatch => Reel;
        public Unlock Unlock => Unlockables.Of(UnlockId);
        /// <summary>The angler level that unlocks it in Career (0 if a milestone does).</summary>
        public int Level => Unlock.Level;

        /// <summary>What the rod multiplies fish weight by.</summary>
        public float WeightMultiplier { get; }
        /// <summary>What a perfect catch pays with this rod, or null for the usual.</summary>
        public float? PerfectMultiplier { get; }
        /// <summary>Extra trait rolls for a fish that rolled none.</summary>
        public int TraitRerolls { get; }
        /// <summary>What it does in the catch bar fight.</summary>
        public IReadOnlyList<BarPerk> BarPerks { get; }

        private readonly int[] _ratings;

        /// <summary>The rating (−3 … +3) for a stat.</summary>
        public int Rating(RodStat stat) => _ratings[(int)stat];

        // The multipliers the game uses, from the ratings
        public float ZoneSpeed => RodStats.Value(RodStat.Handling, Rating(RodStat.Handling));
        public float ZoneSize => RodStats.Value(RodStat.CatchZone, Rating(RodStat.CatchZone));
        public float FightLength => RodStats.Value(RodStat.ReelSpeed, Rating(RodStat.ReelSpeed));
        public float WaitTime => RodStats.Value(RodStat.BiteSpeed, Rating(RodStat.BiteSpeed));

        // Looks
        public Color Handle { get; }
        public Color Reel { get; }
        /// <summary>The blank's color.</summary>
        public Color Blank { get; }
        public float Thickness { get; }

        public string Hex => "#" + ColorUtility.ToHtmlStringRGB(Reel);

        public static IReadOnlyList<RodType> All => ContentDb.Current.Rods;
        public static RodType Starter => All[0];
        /// <summary>A saved rod id, including retired rods and old ids; the starter rod if it's unknown.</summary>
        public static RodType Find(string id) => ContentDb.Current.FindRod(id) ?? Starter;

        private RodType(RodData data, IReadOnlyList<BarPerk> perks)
        {
            Id = data.Id;
            Retired = data.Retired;
            Aliases = data.Aliases ?? new List<string>();
            WeightMultiplier = data.WeightMultiplier ?? 1f;
            PerfectMultiplier = data.PerfectMultiplier;
            TraitRerolls = data.TraitRerolls ?? 0;
            BarPerks = perks;
            var r = data.Ratings ?? new RatingData();
            _ratings = new[] { r.Handling, r.CatchZone, r.ReelSpeed, r.BiteSpeed };
            Handle = ContentColor.Parse(data.Look.Handle);
            Reel = ContentColor.Parse(data.Look.Reel);
            Blank = ContentColor.Parse(data.Look.Blank);
            Thickness = data.Look.Thickness ?? 1f;
        }

        /// <summary>The numbers its description can show.</summary>
        public Dictionary<string, object> Tokens()
        {
            var tokens = new Dictionary<string, object>
            {
                ["weight"] = WeightMultiplier,
                ["rerolls"] = TraitRerolls,
            };
            if (PerfectMultiplier != null) tokens["perfect"] = PerfectMultiplier.Value;
            foreach (var perk in BarPerks) perk.AddTokens(tokens);
            return tokens;
        }

        /// <summary>Builds a rod from its rods.json entry, or null with the errors added.</summary>
        internal static RodType Create(RodData data, List<string> errors)
        {
            int before = errors.Count;
            string name = data.Id ?? "(no id)";
            void Problem(string message) => errors.Add($"rods.json: rod \"{name}\": {message}");

            if (!ContentId.IsValid(data.Id)) Problem("its id must be lowercase letters, numbers, _ or - (a pack:item prefix is reserved).");

            var perks = new List<BarPerk>();
            foreach (var entry in data.BarPerks ?? new List<JObject>())
            {
                var perk = Minigame.Perks.BarPerks.Create(entry, name, errors);
                if (perk != null) perks.Add(perk);
            }
            foreach (string problem in Minigame.Perks.BarPerks.Problems(perks)) Problem(problem);

            var r = data.Ratings ?? new RatingData();
            foreach (int rating in new[] { r.Handling, r.CatchZone, r.ReelSpeed, r.BiteSpeed })
                if (rating < RodStats.MinRating || rating > RodStats.MaxRating) Problem($"rating {rating} is outside {RodStats.MinRating} to +{RodStats.MaxRating}.");

            if (data.WeightMultiplier <= 0f) Problem("weightMultiplier must be above 0.");
            if (data.PerfectMultiplier <= 0f) Problem("perfectMultiplier must be above 0.");
            if (data.TraitRerolls < 0) Problem("traitRerolls can't be below 0.");
            if (data.Look == null) Problem("it has no look.");
            else
            {
                foreach (string color in new[] { data.Look.Handle, data.Look.Reel, data.Look.Blank })
                    if (!ContentColor.IsValid(color)) Problem($"\"{color}\" isn't a color like #FF9940.");
                if (data.Look.Thickness <= 0f) Problem("thickness must be above 0.");
            }
            return errors.Count == before ? new RodType(data, perks) : null;
        }
    }

#pragma warning disable CS0649 // filled in from JSON
    internal sealed class RodData
    {
        public string Id;
        public bool Retired;
        public List<string> Aliases;
        public RatingData Ratings;
        public float? WeightMultiplier;
        public float? PerfectMultiplier;
        public int? TraitRerolls;
        public List<JObject> BarPerks;
        public RodLookData Look;
    }

    internal sealed class RatingData
    {
        public int Handling, CatchZone, ReelSpeed, BiteSpeed;
    }

    internal sealed class RodLookData
    {
        public string Handle, Reel, Blank;
        public float? Thickness;
    }
#pragma warning restore CS0649
}
