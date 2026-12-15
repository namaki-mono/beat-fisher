using System;
using System.Linq;
using BeatFisher.Data;
using BeatFisher.Fish;
using BeatFisher.Input;
using BeatFisher.UI;
using BeatFisher.World;
using UnityEngine;
using Zenject;

namespace BeatFisher.Core
{
    /// <summary>
    /// Dresses the rod and bobber in the picked cosmetics (2.7g): each slot's default look, saber colors or picked color,
    /// and runs the Customize panel's preview turntable. Saber looks follow the hand holding the rod (the right hand's
    /// color while it's on the stand).
    /// </summary>
    internal class CosmeticDresser : IInitializable, IDisposable
    {
        private readonly FishingWorld _world;
        private readonly ModeRules _mode;
        private readonly Unlocks _unlocks;
        private readonly Loadout _loadout;
        private readonly CosmeticPrefs _cosmetics;
        private readonly FishingSession _session;
        private readonly HandInput _input;
        private readonly Angler _angler;
        private readonly FishingMode _fishingMode;
        private readonly DockDecor _decor;
        private CosmeticPreview _preview;
        private bool _previewShown;

        public CosmeticDresser(FishingWorld world, ModeRules mode, Unlocks unlocks, Loadout loadout, CosmeticPrefs cosmetics, FishingSession session, HandInput input, Angler angler, FishingMode fishingMode,
            DockDecor decor)
        {
            _world = world;
            _mode = mode;
            _unlocks = unlocks;
            _loadout = loadout;
            _cosmetics = cosmetics;
            _session = session;
            _input = input;
            _angler = angler;
            _fishingMode = fishingMode;
            _decor = decor;
        }

        public void Initialize()
        {
            _preview = CosmeticPreview.Create(_world.Root);
            _cosmetics.CosmeticsChanged += Apply;
            _loadout.RodChanged += Apply;
            _mode.ModeChanged += Apply;
            _session.StateChanged += OnStateChanged;
            // A level up can unlock a look that was picked in Free Play
            _angler.XpGained += OnXpGained;
            _fishingMode.ActiveChanged += UpdatePreview;
            // The plaque and aquarium on the turntable show the heaviest catch too
            _decor.CatchChanged += Apply;
            Apply();
        }

        public void Dispose()
        {
            _cosmetics.CosmeticsChanged -= Apply;
            _loadout.RodChanged -= Apply;
            _mode.ModeChanged -= Apply;
            _session.StateChanged -= OnStateChanged;
            _angler.XpGained -= OnXpGained;
            _fishingMode.ActiveChanged -= UpdatePreview;
            _decor.CatchChanged -= Apply;
            if (_preview != null) UnityEngine.Object.Destroy(_preview.gameObject);
        }

        /// <summary>The Customize panel shows the preview turntable beside it while it's up.</summary>
        public void ShowPreview(bool shown)
        {
            _previewShown = shown;
            UpdatePreview();
        }

        // The Dock tab's piece on the turntable: a Skin or a Decoration (null: the rod, for the Rod tab)
        private object _previewItem;

        /// <summary>Puts a dock piece on the turntable (a skin or decoration being browsed, locked or not), or with null the rod.</summary>
        public void PreviewDock(object item)
        {
            _previewItem = item;
            Apply();
        }

        // Dock pieces on the turntable: scaled to fill the card, and lowered so they sit centered on it
        private const float TackleBoxScale = 1.2f, TackleBoxDrop = -0.12f;
        private const float ContainerScale = 0.62f, ContainerDrop = -0.43f;
        private const float DecorScale = 1.4f * DockDecor.Size, DecorDrop = -0.3f;

        private void ShowPreviewDock()
        {
            switch (_previewItem)
            {
                case Skin skin when skin.Kind == SkinKind.TackleBox:
                    _preview.ShowDock(skin, h => TackleBoxModel.Create(h, true, skin.Id).transform, TackleBoxScale, TackleBoxDrop);
                    break;
                case Skin skin:
                    _preview.ShowDock(skin, h =>
                    {
                        var container = RodHolderModel.Create(skin.Id, h, true);
                        container.SetRods(RodType.All.Where(_unlocks.IsUnlocked).ToList(), null);
                        return container.transform;
                    }, ContainerScale, ContainerDrop);
                    break;
                case Decoration decoration:
                    _decor.Dress(_preview.ShowDock(decoration, h => DecorModels.Build(decoration.Id, h), DecorScale, DecorDrop));
                    break;
                default:
                    _preview.ShowDock(null, null, 1f, 0f);
                    break;
            }
        }

        // Only beside the panel: it goes when the rod is picked up or the panels hide (fishing mode)
        private bool PreviewVisible => _previewShown && _session.RodHand == null && !_fishingMode.Active;

        private void UpdatePreview()
        {
            if (_preview == null) return;
            bool visible = PreviewVisible;
            if (_preview.gameObject.activeSelf == visible) return;
            _preview.gameObject.SetActive(visible);
            if (visible) Apply();
        }

        // Grabbing or putting down the rod changes which hand's saber color applies (and hides or brings back the preview)
        private void OnStateChanged(FishingState state)
        {
            UpdatePreview();
            Apply();
        }

        private void OnXpGained(XpGain gain)
        {
            if (gain.LeveledUp) Apply();
        }

        // The color picker being dragged: its color shows live in place of the slot's saved one, until Done or Cancel
        private CosmeticSlot? _trialSlot;
        private Color _trialColor;

        /// <summary>Shows <paramref name="color"/> for a Custom slot while its picker is open, or with null goes back to the saved color.</summary>
        public void PreviewCustom(CosmeticSlot slot, Color? color)
        {
            _trialSlot = color.HasValue ? slot : (CosmeticSlot?)null;
            if (color is Color c) _trialColor = c;
            Apply();
        }

        private Color Custom(CosmeticSlot slot) => _trialSlot == slot ? _trialColor : _cosmetics.CustomColor(slot);

        /// <summary>A slot's color for a hand (null: the slot's "nothing", i.e. no tip glow or the rod's own blank).</summary>
        private Color? SlotColor(CosmeticSlot slot, Color handColor, Color defaultColor, bool defaultIsNone = false) => _cosmetics.Look(slot) switch
        {
            CosmeticLook.Saber => handColor,
            CosmeticLook.Custom => Custom(slot),
            _ => defaultIsNone ? (Color?)null : defaultColor,
        };

        private void Apply()
        {
            Color left = _input.SaberColor(Hand.Left), right = _input.SaberColor(Hand.Right);
            Hand? holding = _session.RodHand;
            Color handColor = holding == Hand.Left ? left : right;

            var bobberLook = _cosmetics.Look(CosmeticSlot.Bobber);
            Color top = bobberLook == CosmeticLook.Saber ? left : bobberLook == CosmeticLook.Custom ? Custom(CosmeticSlot.Bobber) : Cosmetics.BobberTop;
            Color bottom = bobberLook == CosmeticLook.Saber ? right : Cosmetics.BobberBottom;
            Color line = SlotColor(CosmeticSlot.Line, handColor, Cosmetics.LineWhite).Value;
            Color? tip = SlotColor(CosmeticSlot.TipGlow, handColor, default, true);
            // Saber colors only while held; a custom color on the stand too
            var rodLook = _cosmetics.Look(CosmeticSlot.RodColor);
            Color? blank = rodLook == CosmeticLook.Custom ? Custom(CosmeticSlot.RodColor)
                : rodLook == CosmeticLook.Saber && holding != null ? handColor : (Color?)null;

            _world.Bobber.SetColors(top, bottom);
            _world.Line.SetColor(line);
            _world.Rod.SetLineColor(line);
            _world.Rod.SetTipGlow(tip);
            _world.Rod.SetBlankOverride(blank);

            // The preview shows the rod as if held in the right hand
            if (PreviewVisible)
            {
                _preview.Show(_loadout.CurrentRod, top, bottom, SlotColor(CosmeticSlot.Line, right, Cosmetics.LineWhite).Value,
                    SlotColor(CosmeticSlot.TipGlow, right, default, true), SlotColor(CosmeticSlot.RodColor, right, default, true));
                ShowPreviewDock();
            }
        }
    }
}
