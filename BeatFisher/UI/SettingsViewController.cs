using System;
using System.Collections.Generic;
using System.Linq;
using BeatFisher.Configuration;
using BeatFisher.Content;
using BeatFisher.Core;
using BeatFisher.Fish;
using BeatFisher.Minigame;
using BeatFisher.World;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using BeatSaberMarkupLanguage.ViewControllers;

namespace BeatFisher.UI
{
    /// <summary>The BeatFisher settings screen. Values bind straight to the config and apply immediately.</summary>
    [ViewDefinition("BeatFisher.UI.SettingsView.bsml")]
    internal class SettingsViewController : BSMLAutomaticViewController
    {
        private static PluginConfig Config => PluginConfig.Instance;

        /// <summary>Raised when the master switch changes.</summary>
        public event Action<bool> EnabledChanged;
        /// <summary>Raised when the pond filters change, so stocked candidates can be refreshed.</summary>
        public event Action PondFiltersChanged;
        /// <summary>Raised by the Developer tab's sample level-up banner button.</summary>
        public event Action TestLevelUpClicked;
        /// <summary>Raised by the Developer tab's Shader Test button.</summary>
        public event Action ShaderTestClicked;

        private ModeRules _mode;
        private Loadout _loadout;
        private DevCheats _cheats;

        public void Setup(ModeRules mode, Loadout loadout, DevCheats cheats)
        {
            if (_loadout != null) _loadout.RodChanged -= OnRodChanged;
            _mode = mode;
            _loadout = loadout;
            _cheats = cheats;
            _loadout.RodChanged += OnRodChanged;
        }

        protected override void OnDestroy()
        {
            if (_loadout != null) _loadout.RodChanged -= OnRodChanged;
            base.OnDestroy();
        }

        /// <summary>A rod picked in Free Play loads its stats into the Rod sliders: show them.</summary>
        private void OnRodChanged()
        {
            NotifyPropertyChanged(nameof(RodHandling));
            NotifyPropertyChanged(nameof(RodCatchZone));
            NotifyPropertyChanged(nameof(RodReelSpeed));
            NotifyPropertyChanged(nameof(RodBiteSpeed));
        }

        [UIValue("version")] private string Version => $"{Plugin.Metadata.Name} {Plugin.Metadata.HVersion}";

#pragma warning disable CS0649 // assigned by BSML
        [UIComponent("rod-tab")] private Tab _rodTab;
        [UIComponent("dev-tab")] private Tab _devTab;
#pragma warning restore CS0649

        [UIAction("#post-parse")] private void PostParse() => UpdateTabs();

        protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            base.DidActivate(firstActivation, addedToHierarchy, screenSystemEnabling);
            UpdateTabs();
        }

        /// <summary>The Rod tab only shows in Free Play, the Developer tab only in Developer Mode.</summary>
        private void UpdateTabs()
        {
            // Only on a real change: each set refreshes the selector, and a refresh while the screen is closed
            // resets the tab buttons to the first tab but leaves the old tab's rows showing (BSML)
            SetVisible(_rodTab, _mode?.IsFreePlay == true);
            SetVisible(_devTab, Config.DeveloperMode);
        }

        private static void SetVisible(Tab tab, bool visible)
        {
            if (tab != null && tab.IsVisible != visible) tab.IsVisible = visible;
        }

        // Game mode (the values are the modes; the formatter names them)
        [UIValue("modes")] private List<object> Modes => new List<object> { GameMode.Career, GameMode.FreePlay };

        [UIValue("mode")]
        private object Mode
        {
            get => Config.Mode;
            set
            {
                _mode?.SetMode((GameMode)value);
                UpdateTabs();
            }
        }

        [UIAction("mode-name")] private string FormatMode(object mode) => Loc.Get((GameMode)mode == GameMode.FreePlay ? "BF_UI_FREE_PLAY" : "BF_UI_CAREER");

        [UIValue("enabled")]
        private bool Enabled
        {
            get => Config.Enabled;
            set
            {
                if (Config.Enabled == value) return;
                Config.Enabled = value;
                EnabledChanged?.Invoke(value);
            }
        }

        // General and comfort
        [UIValue("input-modes")] private List<object> InputModes => Enum.GetValues(typeof(BarInputMode)).Cast<object>().ToList();
        [UIValue("input-mode")] private object InputMode { get => Config.InputMode; set => Config.InputMode = (BarInputMode)value; }
        [UIValue("tilt-sensitivity")] private float TiltSensitivity { get => Config.TiltSensitivity; set => Config.TiltSensitivity = value; }
        [UIValue("haptics")] private bool Haptics { get => Config.HapticsEnabled; set => Config.HapticsEnabled = value; }

        // Catch difficulty and bar size
        [UIValue("difficulties")] private List<object> Difficulties => Enum.GetValues(typeof(CatchDifficulty)).Cast<object>().ToList();
        [UIValue("difficulty")] private object Difficulty { get => Config.Difficulty; set => Config.Difficulty = (CatchDifficulty)value; }
        [UIValue("bar-scale")] private float BarScale { get => Config.CatchBarScale; set => Config.CatchBarScale = value; }
        [UIValue("fight-timer")] private bool FightTimer { get => Config.ShowFightTimer; set => Config.ShowFightTimer = value; }

        // Rod (Free Play's sliders; Career uses the rod's own)
        [UIValue("rod-handling")] private int RodHandling { get => Config.RodHandling; set => Config.RodHandling = value; }
        [UIValue("rod-catch-zone")] private int RodCatchZone { get => Config.RodCatchZone; set => Config.RodCatchZone = value; }
        [UIValue("rod-reel-speed")] private int RodReelSpeed { get => Config.RodReelSpeed; set => Config.RodReelSpeed = value; }
        [UIValue("rod-bite-speed")] private int RodBiteSpeed { get => Config.RodBiteSpeed; set => Config.RodBiteSpeed = value; }

        // Developer cheats (Developer Mode). The values are the config's option ids; the formatters name them.
        [UIValue("trait-options")]
        private List<object> TraitOptions => new object[] { DevCheats.RandomOption, DevCheats.NoTraitOption }
            .Concat(FishTraits.All.Where(t => t != FishTrait.None).Select(t => (object)t.ToString())).ToList();

        [UIValue("forced-trait")]
        private object ForcedTrait
        {
            get => Config.ForcedTrait == DevCheats.RandomOption || Config.ForcedTrait == DevCheats.NoTraitOption
                ? Config.ForcedTrait
                : FishTraits.Parse(Config.ForcedTrait).ToString();
            set => Config.ForcedTrait = (string)value;
        }

        [UIAction("trait-option")]
        private string FormatTraitOption(object option) =>
            (string)option == DevCheats.RandomOption ? "Random" : (string)option == DevCheats.NoTraitOption ? "None" : FishTraits.Name(FishTraits.Parse((string)option));

        [UIValue("family-options")]
        private List<object> FamilyOptions => new object[] { DevCheats.RandomOption }.Concat(Species.Families.Select(f => (object)DevCheats.FamilyOption(f))).ToList();

        [UIValue("forced-family")]
        private object ForcedFamily
        {
            get => Species.Families.Any(f => DevCheats.FamilyOption(f) == Config.ForcedFamily) ? Config.ForcedFamily : DevCheats.RandomOption;
            set => _cheats?.SetForcedFamily((string)value);
        }

        [UIAction("family-option")]
        private string FormatFamilyOption(object option) =>
            Species.Families.FirstOrDefault(f => DevCheats.FamilyOption(f) == (string)option)?.BaseFish ?? "Random";

        [UIValue("instant-bite")] private bool InstantBite { get => Config.InstantBite; set => Config.InstantBite = value; }
        [UIValue("instant-catch")] private bool InstantCatch { get => Config.InstantCatch; set => Config.InstantCatch = value; }

        // Pond (rating is stored 0..1, shown as a percentage)
        [UIValue("min-rating")]
        private int MinRating
        {
            get => (int)Math.Round(Config.MinRating * 100f);
            set { Config.MinRating = value / 100f; PondFiltersChanged?.Invoke(); }
        }

        [UIValue("min-upvotes")]
        private int MinUpvotes
        {
            get => Config.MinUpvotes;
            set { Config.MinUpvotes = value; PondFiltersChanged?.Invoke(); }
        }

        // Pond Size (World/PondShape.cs ids), and the Mini pond's spot (stored in meters, shown in centimeters)
        [UIValue("pond-sizes")] private List<object> PondSizes => PondSize.All.Cast<object>().ToList();

        [UIValue("pond-size")]
        private object PondSizeValue
        {
            get => PondSize.Parse(Config.PondSize);
            set
            {
                Config.PondSize = (string)value;
                NotifyPropertyChanged(nameof(MiniPond));
            }
        }

        [UIValue("mini-pond")] private bool MiniPond => PondSize.Parse(Config.PondSize) == PondSize.Mini;

        [UIValue("mini-pond-x")]
        private int MiniPondX
        {
            get => (int)Math.Round(Config.MiniPondX * 100f);
            set => Config.MiniPondX = value / 100f;
        }

        [UIValue("mini-pond-z")]
        private int MiniPondZ
        {
            get => (int)Math.Round(Config.MiniPondZ * 100f);
            set => Config.MiniPondZ = value / 100f;
        }

        [UIAction("pond-size-name")]
        private string FormatPondSize(object value)
        {
            switch ((string)value)
            {
                case PondSize.Standard: return Loc.Get("BF_POND_SIZE_STANDARD");
                case PondSize.Mini: return Loc.Get("BF_POND_SIZE_MINI");
                default: return Loc.Get("BF_POND_SIZE_FULL");
            }
        }

        // Audio (stored 0..1, shown as a percentage)
        [UIValue("sfx-volume")]
        private int SfxVolume
        {
            get => (int)Math.Round(Config.SfxVolume * 100f);
            set => Config.SfxVolume = value / 100f;
        }

        // Comfort
        [UIValue("hook-flick")] private float HookFlick { get => Config.HookFlickSpeed; set => Config.HookFlickSpeed = value; }
        // Stored in meters, shown in centimeters
        [UIValue("stand-height")]
        private int StandHeight
        {
            get => (int)Math.Round(Config.RodStandHeight * 100f);
            set => Config.RodStandHeight = value / 100f;
        }
        // Developer
        [UIValue("debug-overlay")] private bool DebugOverlay { get => Config.DebugOverlay; set => Config.DebugOverlay = value; }
        private string _contentStatus = "";
        [UIValue("content-status")] private string ContentStatus => _contentStatus;

        [UIAction("reload-content")]
        private void OnReloadContent()
        {
            _contentStatus = ContentOverrides.Reload();
            _loadout?.NotifyContentReloaded();
            Plugin.Log.Info(_contentStatus);
            NotifyPropertyChanged(nameof(ContentStatus));
        }

        [UIAction("test-level-up")] private void OnTestLevelUp() => TestLevelUpClicked?.Invoke();
        [UIAction("shader-test")] private void OnShaderTest() => ShaderTestClicked?.Invoke();

        [UIAction("difficulty-name")] private string FormatDifficulty(object value) => Loc.Get("BF_SET_DIFFICULTY_" + value.ToString().ToUpperInvariant());
        [UIAction("input-name")] private string FormatInputMode(object value) => Loc.Get("BF_SET_INPUT_" + value.ToString().ToUpperInvariant());
        [UIAction("multiplier")] private string FormatMultiplier(float value) => Loc.Get("BF_FMT_TIMES", ("n", value));
        /// <summary>The flick speed (m/s) with a feel word, e.g. "3.2 · Normal".</summary>
        [UIAction("flick")] private string FormatFlick(float value) =>
            $"{value.ToString("0.0", Loc.Culture)} · {Loc.Get(value <= 2.5f ? "BF_SET_FLICK_GENTLE" : value <= 4.5f ? "BF_SET_FLICK_NORMAL" : "BF_SET_FLICK_FIRM")}";
        [UIAction("percent")] private string FormatPercent(int value) => Loc.Get("BF_FMT_PERCENT", ("n", value));
        [UIAction("rating")] private string FormatRating(int value) => value > 0 ? $"+{value}" : value < 0 ? $"−{-value}" : "0";
        [UIAction("centimeters")] private string FormatCentimeters(int value) => Loc.Get("BF_FMT_CM", ("n", value));
    }
}
