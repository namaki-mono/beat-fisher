using System;
using BeatFisher.Content;
using UnityEngine;
using Random = System.Random;

namespace BeatFisher.Fish
{
    /// <summary>Trait names, colors, XP and rolling (the trait itself is <see cref="FishTrait"/>).</summary>
    internal static class FishTraits
    {
        private static TraitTuning T => Tuning.Current.Traits;

        private static readonly FishTrait[] Rollable = { FishTrait.Teleporting, FishTrait.Dancer, FishTrait.Chonky, FishTrait.Spinny, FishTrait.Chameleon };

        /// <summary>The traits in order, for the debug cycle.</summary>
        public static readonly FishTrait[] All = (FishTrait[])Enum.GetValues(typeof(FishTrait));

        /// <summary>The trait's name for players (BF_TRAIT_(NAME) in strings.csv); saves keep the enum's own name.</summary>
        public static string Name(FishTrait trait) => trait == FishTrait.None ? "" : Loc.Get("BF_TRAIT_" + trait.ToString().ToUpperInvariant());

        public static float XpMultiplier(FishTrait trait) => trait == FishTrait.None ? 1f : T.Xp[XpKey(trait)];

        /// <summary>Its name under traits.xp in balance.json.</summary>
        public static string XpKey(FishTrait trait) => trait.ToString().ToLowerInvariant();

        public static Color Color(FishTrait trait)
        {
            switch (trait)
            {
                case FishTrait.Teleporting: return new Color(0.78f, 0.6f, 1f);
                case FishTrait.Dancer: return new Color(1f, 0.54f, 0.85f);
                case FishTrait.Chonky: return new Color(1f, 0.69f, 0.4f);
                case FishTrait.Golden: return new Color(1f, 0.74f, 0.05f);
                case FishTrait.Spinny: return new Color(0.5f, 0.91f, 1f);
                case FishTrait.Chameleon: return new Color(0.45f, 0.85f, 0.65f);
                default: return UnityEngine.Color.white;
            }
        }

        public static string Hex(FishTrait trait) => "#" + ColorUtility.ToHtmlStringRGB(Color(trait));

        /// <summary>The trait name in its color (rich text), or "" for none.</summary>
        public static string Colored(FishTrait trait) => trait == FishTrait.None ? "" : $"<color={Hex(trait)}>{Name(trait)}</color>";

        /// <summary>A saved trait name; "Groovy" was Dancer's first form.</summary>
        public static FishTrait Parse(string name) =>
            name == "Groovy" ? FishTrait.Dancer : Enum.TryParse(name, out FishTrait trait) ? trait : FishTrait.None;

        /// <summary>
        /// A fresh fish's trait: Golden at the flat traits.goldenChance, otherwise one of the rest 20% of the time, half of those the
        /// family's favorite (Wild has none, so its picks are all even).
        /// </summary>
        public static FishTrait Roll(FishFamily family, Random rng)
        {
            var t = T;
            if (rng.NextDouble() < t.GoldenChance) return FishTrait.Golden;
            if (rng.NextDouble() >= t.TraitChance) return FishTrait.None;
            var favorites = family?.Favorites ?? new FishTrait[0];
            if (favorites.Length > 0 && rng.NextDouble() < t.FavoriteShare)
                return favorites[rng.Next(favorites.Length)];
            return Rollable[rng.Next(Rollable.Length)];
        }

        /// <summary>Gives a profile a trait, undoing the old one's side effects (Chonky's weight).</summary>
        public static void Apply(FishProfile profile, FishTrait trait)
        {
            if (profile.Trait == trait) return;
            float weight = profile.WeightKg;
            if (profile.Trait == FishTrait.Chonky) weight /= T.ChonkyWeight;
            if (trait == FishTrait.Chonky) weight *= T.ChonkyWeight;
            profile.WeightKg = (float)Math.Round(weight, 1);
            profile.Trait = trait;
        }
    }
}
