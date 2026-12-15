using System.Collections.Generic;
using System.Linq;
using BeatFisher.Content;
using UnityEngine;

namespace BeatFisher.Fish
{
    /// <summary>The cosmetic slots around the rod, in the order the Customize panel lists them.</summary>
    internal enum CosmeticSlot
    {
        Bobber,
        Line,
        TipGlow,
        RodColor,
    }

    /// <summary>How a slot is colored: its default look, the player's saber colors, or a color they picked.</summary>
    internal enum CosmeticLook
    {
        Default,
        Saber,
        Custom,
    }

    /// <summary>
    /// The cosmetic slots (2.7g). Cosmetics only change colors, never the game. Each slot unlocks as a whole in Career
    /// (its Saber Colors and Custom looks together); Free Play has them all. A locked slot keeps its default look.
    /// </summary>
    internal static class Cosmetics
    {
        public static readonly CosmeticSlot[] Slots = { CosmeticSlot.Bobber, CosmeticSlot.Line, CosmeticSlot.TipGlow, CosmeticSlot.RodColor };
        public static readonly CosmeticLook[] Looks = { CosmeticLook.Default, CosmeticLook.Saber, CosmeticLook.Custom };

        // The default looks' colors
        public static readonly Color BobberTop = new Color(0.95f, 0.2f, 0.2f);
        public static readonly Color BobberBottom = new Color(0.95f, 0.95f, 0.95f);
        public static readonly Color LineWhite = new Color(0.95f, 0.95f, 0.95f);
        // A fresh tip glow or rod color starts the picker here
        private static readonly Color TipStart = new Color(0.35f, 0.9f, 1f);
        private static readonly Color RodStart = new Color(0.25f, 0.45f, 0.85f);

        /// <summary>The slot's name on the Customize panel.</summary>
        public static string SlotName(CosmeticSlot slot) => Loc.Get(SlotKey(slot));

        /// <summary>The slot's name key, also used by the Customize panel's rows.</summary>
        public static string SlotKey(CosmeticSlot slot) => slot switch
        {
            CosmeticSlot.Bobber => "BF_COSMETIC_BOBBER",
            CosmeticSlot.Line => "BF_COSMETIC_LINE",
            CosmeticSlot.TipGlow => "BF_COSMETIC_TIP_GLOW",
            _ => "BF_COSMETIC_ROD_COLOR",
        };

        /// <summary>The unlock's name, as the level-up banner and "Next unlock" show it.</summary>
        public static string UnlockName(CosmeticSlot slot) => Loc.Get(slot switch
        {
            CosmeticSlot.Bobber => "BF_COSMETIC_BOBBER_UNLOCK",
            CosmeticSlot.Line => "BF_COSMETIC_LINE_UNLOCK",
            CosmeticSlot.TipGlow => "BF_COSMETIC_TIP_GLOW",
            _ => "BF_COSMETIC_ROD_COLOR_UNLOCK",
        });

        /// <summary>The angler level that unlocks the slot in Career (0 if a milestone does).</summary>
        public static int Level(CosmeticSlot slot) => Unlockable(slot).Unlock.Level;

        private static readonly Dictionary<CosmeticSlot, SlotUnlock> SlotUnlocks = new Dictionary<CosmeticSlot, SlotUnlock>
        {
            [CosmeticSlot.Bobber] = new SlotUnlock(CosmeticSlot.Bobber, "bobber"),
            [CosmeticSlot.Line] = new SlotUnlock(CosmeticSlot.Line, "line"),
            [CosmeticSlot.TipGlow] = new SlotUnlock(CosmeticSlot.TipGlow, "tip_glow"),
            [CosmeticSlot.RodColor] = new SlotUnlock(CosmeticSlot.RodColor, "rod_color"),
        };

        /// <summary>A slot as something the ladder can unlock.</summary>
        public static IUnlockable Unlockable(CosmeticSlot slot) => SlotUnlocks[slot];

        private sealed class SlotUnlock : IUnlockable
        {
            private readonly CosmeticSlot _slot;

            public SlotUnlock(CosmeticSlot slot, string id)
            {
                _slot = slot;
                UnlockId = "look:" + id;
            }

            public string UnlockId { get; }
            public UnlockKind Kind => UnlockKind.Look;
            public string UnlockName => Cosmetics.UnlockName(_slot);
            public Color Swatch => Cosmetics.Swatch(_slot);
            public Unlock Unlock => Unlockables.Of(UnlockId);
        }

        public static string LookName(CosmeticLook look) => Loc.Get("BF_COSMETIC_LOOK_" + look.ToString().ToUpperInvariant());

        /// <summary>Where the color picker starts for a slot that has no custom color yet.</summary>
        public static Color DefaultCustom(CosmeticSlot slot) => slot switch
        {
            CosmeticSlot.Bobber => BobberTop,
            CosmeticSlot.Line => LineWhite,
            CosmeticSlot.TipGlow => TipStart,
            _ => RodStart,
        };

        /// <summary>A color to show the unlock by in banners.</summary>
        public static Color Swatch(CosmeticSlot slot) => slot switch
        {
            CosmeticSlot.Bobber => new Color(1f, 0.45f, 0.45f),
            CosmeticSlot.Line => LineWhite,
            CosmeticSlot.TipGlow => TipStart,
            _ => new Color(0.55f, 0.7f, 1f),
        };

        /// <summary>The config value for a look ("default", "saber", "custom").</summary>
        public static string Id(CosmeticLook look) => look.ToString().ToLowerInvariant();

        public static CosmeticLook ParseLook(string id) => id == "saber" ? CosmeticLook.Saber : id == "custom" ? CosmeticLook.Custom : CosmeticLook.Default;

        public static string Hex(Color color) => "#" + ColorUtility.ToHtmlStringRGB(color);

        public static Color ParseColor(string hex, CosmeticSlot slot) =>
            !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var color) ? color : DefaultCustom(slot);
    }

    /// <summary>The dock pieces that come in skins.</summary>
    internal enum SkinKind
    {
        TackleBox,
        RodContainer,
    }

    /// <summary>
    /// A model variant for a dock piece (2.7g): a tackle box or a rod container. The first of each kind is the default;
    /// Career unlocks the rest by level, Free Play has them all. Only the look changes.
    /// </summary>
    internal class Skin : IUnlockable
    {
        public SkinKind Kind { get; }
        public string Id { get; }
        /// <summary>BF_SKIN_(ID) in strings.csv.</summary>
        public string Name => Loc.Get("BF_SKIN_" + Id.ToUpperInvariant());

        private Skin(SkinKind kind, string id)
        {
            Kind = kind;
            Id = id;
        }

        public const string Barrel = "barrel";
        public const string Crate = "crate";
        public const string Bucket = "bucket";

        // Listed in unlock order per kind
        public static readonly IReadOnlyList<Skin> All = new[]
        {
            new Skin(SkinKind.TackleBox, "classic"),
            new Skin(SkinKind.TackleBox, "toolbox"),
            new Skin(SkinKind.TackleBox, "cooler"),
            new Skin(SkinKind.TackleBox, "lunchbox"),
            new Skin(SkinKind.TackleBox, "chest"),
            new Skin(SkinKind.RodContainer, Barrel),
            new Skin(SkinKind.RodContainer, Crate),
            new Skin(SkinKind.RodContainer, Bucket),
        };

        public static IEnumerable<Skin> OfKind(SkinKind kind) => All.Where(s => s.Kind == kind);
        public static Skin Default(SkinKind kind) => All.First(s => s.Kind == kind);
        public static Skin Find(SkinKind kind, string id) => All.FirstOrDefault(s => s.Kind == kind && s.Id == id) ?? Default(kind);

        public static string KindName(SkinKind kind) => Loc.Get(kind == SkinKind.TackleBox ? "BF_UI_TACKLE_BOX" : "BF_UI_ROD_CONTAINER");

        private static readonly Color SkinSwatch = new Color(0.85f, 0.7f, 0.45f);

        public string UnlockId => "skin:" + Id;
        UnlockKind IUnlockable.Kind => Kind == SkinKind.TackleBox ? UnlockKind.TackleBox : UnlockKind.RodContainer;
        public string UnlockName => Name;
        public Color Swatch => SkinSwatch;
        public Unlock Unlock => Unlockables.Of(UnlockId);
        /// <summary>The angler level that unlocks it in Career (0 if a milestone does).</summary>
        public int Level => Unlock.Level;
        /// <summary>The fishing log milestone that unlocks it in Career, or null if a level does.</summary>
        public Milestone Milestone => Unlock.Milestone;
    }

    /// <summary>The decoration spots: the two ends of the dock, and the water beside it.</summary>
    internal enum DecorSpot
    {
        DockLeft,
        DockRight,
        Water,
    }

    /// <summary>
    /// A decoration for a spot (2.7g). Every spot starts Empty and can be emptied again at any time. Career unlocks the
    /// items by level, Free Play has them all; the same item may sit in both dock spots.
    /// </summary>
    internal class Decoration : IUnlockable
    {
        public string Id { get; }
        /// <summary>BF_DECOR_(ID) in strings.csv.</summary>
        public string Name => Loc.Get("BF_DECOR_" + Id.ToUpperInvariant());
        /// <summary>Sits on the water (the Water spot) rather than on the dock.</summary>
        public bool OnWater { get; }
        public bool IsEmpty => Id == EmptyId;

        private Decoration(string id, bool onWater = false)
        {
            Id = id;
            OnWater = onWater;
        }

        public const string EmptyId = "empty";
        public const string Plaque = "plaque";
        public const string Aquarium = "aquarium";
        public const string Lantern = "lantern";
        public const string Seagull = "seagull";
        public const string Duck = "duck";

        public static readonly Decoration Empty = new Decoration(EmptyId);

        public static readonly IReadOnlyList<Decoration> All = new[]
        {
            Empty,
            new Decoration(Lantern),
            new Decoration(Duck, onWater: true),
            new Decoration(Seagull),
            new Decoration(Plaque),
            new Decoration(Aquarium),
        };

        /// <summary>What can go in a spot: Empty, then the items that fit it.</summary>
        public static IEnumerable<Decoration> For(DecorSpot spot) => All.Where(d => d.IsEmpty || d.OnWater == (spot == DecorSpot.Water));

        public static Decoration Find(string id) => All.FirstOrDefault(d => d.Id == id) ?? Empty;

        public static string SpotName(DecorSpot spot) => Loc.Get(spot switch
        {
            DecorSpot.DockLeft => "BF_DECOR_SPOT_LEFT",
            DecorSpot.DockRight => "BF_DECOR_SPOT_RIGHT",
            _ => "BF_DECOR_SPOT_WATER",
        });

        private static readonly Color DecorSwatch = new Color(0.6f, 0.85f, 0.75f);

        public string UnlockId => "decor:" + Id;
        public UnlockKind Kind => UnlockKind.Decoration;
        public string UnlockName => Name;
        public Color Swatch => DecorSwatch;
        /// <summary>What unlocks it in Career; Empty is always there.</summary>
        public Unlock Unlock => IsEmpty ? Unlock.Starter : Unlockables.Of(UnlockId);
        /// <summary>The angler level that unlocks it in Career (0 if a milestone does).</summary>
        public int Level => Unlock.Level;
        /// <summary>The fishing log milestone that unlocks it in Career, or null if a level does.</summary>
        public Milestone Milestone => Unlock.Milestone;
    }
}
