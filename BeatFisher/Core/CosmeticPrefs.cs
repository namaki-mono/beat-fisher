using System;
using System.Linq;
using BeatFisher.Configuration;
using BeatFisher.Fish;
using UnityEngine;

namespace BeatFisher.Core
{
    /// <summary>
    /// The player's cosmetic picks (2.7g): looks and colors for the rod's slots, skins for the dock pieces, decorations for the
    /// spots, and the catch the plaque and aquarium show. A pick that's still locked falls back to the default.
    /// </summary>
    internal class CosmeticPrefs
    {
        private readonly PluginConfig _config;
        private readonly Unlocks _unlocks;

        public CosmeticPrefs(PluginConfig config, Unlocks unlocks)
        {
            _config = config;
            _unlocks = unlocks;
        }

        /// <summary>Raised after a look, color, skin or decoration is picked (the rod, bobber and preview follow).</summary>
        public event Action CosmeticsChanged;

        // Looks

        /// <summary>A slot's look in use: the one picked, or Default while the slot is locked.</summary>
        public CosmeticLook Look(CosmeticSlot slot) => _unlocks.IsUnlocked(slot) ? Cosmetics.ParseLook(LookId(slot)) : CosmeticLook.Default;

        /// <summary>A slot's picked color (where the picker starts if none was picked yet).</summary>
        public Color CustomColor(CosmeticSlot slot) => Cosmetics.ParseColor(CustomHex(slot), slot);

        private string LookId(CosmeticSlot slot) => slot switch
        {
            CosmeticSlot.Bobber => _config.BobberLook,
            CosmeticSlot.Line => _config.LineLook,
            CosmeticSlot.TipGlow => _config.TipLook,
            _ => _config.RodLook,
        };

        private string CustomHex(CosmeticSlot slot) => slot switch
        {
            CosmeticSlot.Bobber => _config.BobberCustom,
            CosmeticSlot.Line => _config.LineCustom,
            CosmeticSlot.TipGlow => _config.TipCustom,
            _ => _config.RodCustom,
        };

        public void SetLook(CosmeticSlot slot, CosmeticLook look)
        {
            string id = Cosmetics.Id(look);
            switch (slot)
            {
                case CosmeticSlot.Bobber: _config.BobberLook = id; break;
                case CosmeticSlot.Line: _config.LineLook = id; break;
                case CosmeticSlot.TipGlow: _config.TipLook = id; break;
                default: _config.RodLook = id; break;
            }
            Plugin.Log.Info($"{Cosmetics.SlotName(slot)}: {Cosmetics.LookName(look)}.");
            CosmeticsChanged?.Invoke();
        }

        public void SetCustomColor(CosmeticSlot slot, Color color)
        {
            string hex = Cosmetics.Hex(color);
            switch (slot)
            {
                case CosmeticSlot.Bobber: _config.BobberCustom = hex; break;
                case CosmeticSlot.Line: _config.LineCustom = hex; break;
                case CosmeticSlot.TipGlow: _config.TipCustom = hex; break;
                default: _config.RodCustom = hex; break;
            }
            Plugin.Log.Info($"{Cosmetics.SlotName(slot)} color: {hex}.");
            CosmeticsChanged?.Invoke();
        }

        // Skins

        /// <summary>The skin in use for a dock piece: the one picked, or the default while it's locked.</summary>
        public Skin CurrentSkin(SkinKind kind)
        {
            var picked = Skin.Find(kind, kind == SkinKind.TackleBox ? _config.TackleBoxSkin : _config.RodContainer);
            return _unlocks.IsUnlocked(picked) ? picked : Skin.Default(kind);
        }

        public void SetSkin(Skin skin)
        {
            if (skin.Kind == SkinKind.TackleBox) _config.TackleBoxSkin = skin.Id;
            else _config.RodContainer = skin.Id;
            Plugin.Log.Info($"{Skin.KindName(skin.Kind)}: {skin.Name}.");
            CosmeticsChanged?.Invoke();
        }

        // Decorations

        /// <summary>A spot's decoration: the one picked, or Empty while it's locked (or doesn't fit the spot).</summary>
        public Decoration CurrentDecor(DecorSpot spot)
        {
            var picked = Decoration.Find(DecorId(spot));
            return _unlocks.IsUnlocked(picked) && Decoration.For(spot).Contains(picked) ? picked : Decoration.Empty;
        }

        private string DecorId(DecorSpot spot) => spot switch
        {
            DecorSpot.DockLeft => _config.DecorLeft,
            DecorSpot.DockRight => _config.DecorRight,
            _ => _config.DecorWater,
        };

        public void SetDecor(DecorSpot spot, Decoration decoration)
        {
            switch (spot)
            {
                case DecorSpot.DockLeft: _config.DecorLeft = decoration.Id; break;
                case DecorSpot.DockRight: _config.DecorRight = decoration.Id; break;
                default: _config.DecorWater = decoration.Id; break;
            }
            Plugin.Log.Info($"{Decoration.SpotName(spot)}: {decoration.Name}.");
            CosmeticsChanged?.Invoke();
        }

        /// <summary>The map (hash) the trophy plaque or aquarium shows, or null for the heaviest catch.</summary>
        public string DisplayedCatch(string decorationId)
        {
            string hash = decorationId == Decoration.Plaque ? _config.PlaqueCatch : _config.AquariumCatch;
            return string.IsNullOrEmpty(hash) ? null : hash;
        }

        /// <summary>Puts a map on the trophy plaque or aquarium (null goes back to the heaviest catch).</summary>
        public void SetDisplayedCatch(string decorationId, string hash)
        {
            if (decorationId == Decoration.Plaque) _config.PlaqueCatch = hash ?? "";
            else _config.AquariumCatch = hash ?? "";
            Plugin.Log.Info($"{Decoration.Find(decorationId).Name} shows {(hash == null ? "the heaviest catch" : hash)}.");
            CosmeticsChanged?.Invoke();
        }

        /// <summary>
        /// Every slot back to its default look, every dock piece to its default skin and every decoration spot Empty
        /// (the picked colors are kept for next time).
        /// </summary>
        public void ResetCosmetics()
        {
            _config.BobberLook = _config.LineLook = _config.TipLook = _config.RodLook = Cosmetics.Id(CosmeticLook.Default);
            _config.TackleBoxSkin = Skin.Default(SkinKind.TackleBox).Id;
            _config.RodContainer = Skin.Default(SkinKind.RodContainer).Id;
            _config.DecorLeft = _config.DecorRight = _config.DecorWater = Decoration.EmptyId;
            Plugin.Log.Info("Cosmetics reset to default.");
            CosmeticsChanged?.Invoke();
        }
    }
}
