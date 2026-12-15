using System.Linq;
using BeatFisher.BeatSaver;
using BeatFisher.Configuration;
using BeatFisher.Fish;

namespace BeatFisher.Core
{
    /// <summary>The Developer tab's tools. Developer Mode only (any game mode), so leftover settings never touch a player's game.</summary>
    internal class DevCheats
    {
        public const string RandomOption = "random";
        public const string NoTraitOption = "none";
        public const string WildOption = "wild";

        private readonly PluginConfig _config;
        private readonly ModeRules _mode;

        public DevCheats(PluginConfig config, ModeRules mode)
        {
            _config = config;
            _mode = mode;
        }

        private bool On => _mode.DeveloperMode;

        public bool ShowDebugOverlay => On && _config.DebugOverlay;
        public bool InstantBite => On && _config.InstantBite;
        public bool InstantCatch => On && _config.InstantCatch;

        /// <summary>The trait every fish gets, or null to roll as normal.</summary>
        public FishTrait? ForcedTrait
        {
            get
            {
                if (!On || _config.ForcedTrait == RandomOption) return null;
                return _config.ForcedTrait == NoTraitOption ? FishTrait.None : FishTraits.Parse(_config.ForcedTrait);
            }
        }

        /// <summary>Puts the forced trait on a fish, if there is one and a trait is forced.</summary>
        public void ApplyForcedTrait(PondFish fish)
        {
            if (ForcedTrait is FishTrait trait && fish != null)
                FishTraits.Apply(fish.Profile, trait);
        }

        /// <summary>The only family the pond stocks, or null for any.</summary>
        public FishFamily ForcedFamily => On ? FindFamily(_config.ForcedFamily) : null;

        public void SetForcedFamily(string option)
        {
            if (_config.ForcedFamily == option) return;
            _config.ForcedFamily = option;
            Plugin.Log.Info($"Forced fish family: {FindFamily(option)?.BaseFish ?? RandomOption}.");
            if (On) _mode.NotifyPondChanged();
        }

        /// <summary>The config option for a family: its style tag, or "wild".</summary>
        public static string FamilyOption(FishFamily family) => family == Species.Wild ? WildOption : family.StyleTag;

        private static FishFamily FindFamily(string option)
        {
            if (option == WildOption) return Species.Wild;
            return Species.Families.FirstOrDefault(f => f.StyleTag != null && f.StyleTag == option);
        }
    }
}
