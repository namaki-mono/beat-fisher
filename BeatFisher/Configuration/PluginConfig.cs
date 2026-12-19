using System.Runtime.CompilerServices;
using IPA.Config.Stores;
using IPA.Config.Stores.Attributes;
using IPA.Config.Stores.Converters;
using BeatFisher.Minigame;

[assembly: InternalsVisibleTo(GeneratedStore.AssemblyVisibilityTarget)]
namespace BeatFisher.Configuration
{
    public enum BarInputMode
    {
        Tilt,
        Trigger
    }

    public enum GameMode
    {
        Career,
        FreePlay
    }

    internal class PluginConfig
    {
        public static PluginConfig Instance { get; set; }

        /// <summary>Master switch: off hides the lake and rod and stops all fishing (and BeatSaver requests).</summary>
        public virtual bool Enabled { get; set; } = true;

        /// <summary>Career earns XP and uses the rod's stats; Free Play (Developer Mode only) has everything unlocked and its own journal.</summary>
        [UseConverter(typeof(EnumConverter<GameMode>))]
        public virtual GameMode Mode { get; set; } = GameMode.Career;

        // Minigame input
        [UseConverter(typeof(EnumConverter<BarInputMode>))]
        public virtual BarInputMode InputMode { get; set; } = BarInputMode.Tilt;
        public virtual float TiltSensitivity { get; set; } = 1f;

        // Minigame
        [UseConverter(typeof(EnumConverter<CatchDifficulty>))]
        public virtual CatchDifficulty Difficulty { get; set; } = CatchDifficulty.Normal;
        public virtual float CatchBarScale { get; set; } = 1f;
        /// <summary>A "23.4s" fight timer under the catch bar.</summary>
        public virtual bool ShowFightTimer { get; set; } = true;

        // Rod stat ratings (−3 … +3, see RodStats), used as set here in Free Play only (Career uses the rod's own)
        public virtual int RodHandling { get; set; }
        public virtual int RodCatchZone { get; set; }
        public virtual int RodReelSpeed { get; set; }
        public virtual int RodBiteSpeed { get; set; }

        /// <summary>
        /// Developer tools: the Developer settings tab (cheats, debug overlay) and the debug keys. Only set by editing
        /// UserData/BeatFisher.json; nothing in game shows it.
        /// </summary>
        public virtual bool DeveloperMode { get; set; }

        // Developer cheats (Developer Mode only)
        public virtual bool InstantBite { get; set; }
        public virtual bool InstantCatch { get; set; }
        /// <summary>"random", "none" or a trait name.</summary>
        [NonNullable] public virtual string ForcedTrait { get; set; } = "random";
        /// <summary>"random", a family's style tag, or "wild" for maps with no style tag.</summary>
        [NonNullable] public virtual string ForcedFamily { get; set; } = "random";

        // Map pool
        public virtual float MinRating { get; set; } = 0.5f;
        public virtual int MinUpvotes { get; set; }
        [NonNullable] public virtual string Bait { get; set; } = "classic";
        /// <summary>The genre tag the Genre Lure fishes for.</summary>
        [NonNullable] public virtual string BaitGenre { get; set; } = BeatFisher.Fish.Bait.DefaultGenre;
        /// <summary>The rod picked at the stand (Career falls back to the best unlocked one if it is still locked).</summary>
        [NonNullable] public virtual string Rod { get; set; } = "twig";
        /// <summary>Tackle box lid open (full bait picker) or closed (just the bait name).</summary>
        public virtual bool TackleBoxOpen { get; set; } = true;
        public virtual bool RodHolderOpen { get; set; } = true;
        /// <summary>The skins (Fish/Cosmetic.cs Skin ids); Career shows the default while a picked one is still locked.</summary>
        [NonNullable] public virtual string TackleBoxSkin { get; set; } = "classic";
        [NonNullable] public virtual string RodContainer { get; set; } = "barrel";
        /// <summary>The decoration in each spot (Fish/Cosmetic.cs Decoration ids), "empty" by default.</summary>
        [NonNullable] public virtual string DecorLeft { get; set; } = "empty";
        [NonNullable] public virtual string DecorRight { get; set; } = "empty";
        [NonNullable] public virtual string DecorWater { get; set; } = "empty";
        /// <summary>The map (hash) the trophy plaque and aquarium show; empty shows the heaviest catch.</summary>
        [NonNullable] public virtual string PlaqueCatch { get; set; } = "";
        [NonNullable] public virtual string AquariumCatch { get; set; } = "";
        /// <summary>The lake's size (World/PondShape.cs PondSize ids): "full", "standard" or "mini".</summary>
        [NonNullable] public virtual string PondSize { get; set; } = "full";
        /// <summary>How far the Mini pond is moved sideways and forward (meters).</summary>
        public virtual float MiniPondX { get; set; }
        public virtual float MiniPondZ { get; set; }

        // Cosmetics (Fish/Cosmetic.cs): each slot's look ("default", "saber" or "custom") and its picked color ("#RRGGBB",
        // empty until picked). Career keeps a slot on "default" while it's still locked
        [NonNullable] public virtual string BobberLook { get; set; } = "default";
        [NonNullable] public virtual string BobberCustom { get; set; } = "";
        [NonNullable] public virtual string LineLook { get; set; } = "default";
        [NonNullable] public virtual string LineCustom { get; set; } = "";
        [NonNullable] public virtual string TipLook { get; set; } = "default";
        [NonNullable] public virtual string TipCustom { get; set; } = "";
        [NonNullable] public virtual string RodLook { get; set; } = "default";
        [NonNullable] public virtual string RodCustom { get; set; } = "";

        // Tuning (VR feel)
        /// <summary>Upward rod-tip speed (m/s) that counts as a hook flick.</summary>
        public virtual float HookFlickSpeed { get; set; } = 3.5f;
        /// <summary>Height (m above the floor) of the rod's grip resting on its stand.</summary>
        public virtual float RodStandHeight { get; set; } = 1f;
        /// <summary>Shows live cast / hook / tilt numbers next to the player.</summary>
        public virtual bool DebugOverlay { get; set; }

        // Feedback
        public virtual bool HapticsEnabled { get; set; } = true;
        public virtual float SfxVolume { get; set; } = 0.6f;

        public virtual void Changed() { }
    }
}
