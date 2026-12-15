using System;
using System.Collections.Generic;
using System.Linq;
using BeatFisher.Content;
using BeatFisher.Core;
using BeatFisher.Fish;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components.Settings;
using BeatSaberMarkupLanguage.Parser;
using BeatSaberMarkupLanguage.ViewControllers;
using HMUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeatFisher.UI
{
    /// <summary>
    /// The Customize panel (2.7g), swapped in for the journal in the middle of the BeatFisher screen, in two tabs of the
    /// game's own setting rows. Rod: a row per cosmetic slot (Default, Saber Colors, Custom), and with Custom a color button
    /// that opens the color picker; a locked slot stays on Default, shows its level and can't change. Dock: the tackle box
    /// and rod container skins, browsing every skin like the pickers (a locked one shows its level and only previews).
    /// While it's up, the preview turns beside it, showing the rod or the dock piece last browsed.
    /// </summary>
    [ViewDefinition("BeatFisher.UI.CustomizeView.bsml")]
    internal class CustomizeViewController : BSMLAutomaticViewController
    {
        /// <summary>The Journal button: swap back to the journal.</summary>
        public event Action JournalClicked;

        // Every row and cell is pinned to these, above TextMeshPro's own layout values, so the rows line up and stack evenly
        private const float RowHeight = 7f;
        private const float RowSpacing = 1f;
        private const float SettingWidth = 76f;
        private const float CellWidth = 9f;
        // Both pages are as tall as the Dock page (five rows), so the tabs and buttons never move
        private const float PageHeight = 5 * RowHeight + 4 * RowSpacing;
        private static readonly string LockedHex = "#" + ColorUtility.ToHtmlStringRGB(PickerList.LockedColor);
        private static readonly SkinKind[] SkinRows = { SkinKind.TackleBox, SkinKind.RodContainer };
        private static readonly DecorSpot[] DecorRows = { DecorSpot.DockLeft, DecorSpot.DockRight, DecorSpot.Water };

        /// <summary>A look as a row's value, carrying its slot so one formatter can tell when the slot is locked.</summary>
        private class LookOption
        {
            public CosmeticSlot Slot;
            public CosmeticLook Look;
        }

#pragma warning disable CS0649 // assigned by BSML
        [UIComponent("look-0")] private ListSetting _look0;
        [UIComponent("look-1")] private ListSetting _look1;
        [UIComponent("look-2")] private ListSetting _look2;
        [UIComponent("look-3")] private ListSetting _look3;
        [UIComponent("skin-0")] private ListSetting _skin0;
        [UIComponent("skin-1")] private ListSetting _skin1;
        [UIComponent("decor-0")] private ListSetting _decor0;
        [UIComponent("decor-1")] private ListSetting _decor1;
        [UIComponent("decor-2")] private ListSetting _decor2;
        [UIComponent("color-0")] private Button _color0;
        [UIComponent("color-1")] private Button _color1;
        [UIComponent("color-2")] private Button _color2;
        [UIComponent("color-3")] private Button _color3;
        [UIComponent("row-0")] private RectTransform _row0;
        [UIComponent("row-1")] private RectTransform _row1;
        [UIComponent("row-2")] private RectTransform _row2;
        [UIComponent("row-3")] private RectTransform _row3;
        [UIComponent("row-4")] private RectTransform _row4;
        [UIComponent("row-5")] private RectTransform _row5;
        [UIComponent("row-6")] private RectTransform _row6;
        [UIComponent("row-7")] private RectTransform _row7;
        [UIComponent("row-8")] private RectTransform _row8;
        [UIComponent("cell-0")] private RectTransform _cell0;
        [UIComponent("cell-1")] private RectTransform _cell1;
        [UIComponent("cell-2")] private RectTransform _cell2;
        [UIComponent("cell-3")] private RectTransform _cell3;
        [UIComponent("cell-4")] private RectTransform _cell4;
        [UIComponent("cell-5")] private RectTransform _cell5;
        [UIComponent("cell-6")] private RectTransform _cell6;
        [UIComponent("cell-7")] private RectTransform _cell7;
        [UIComponent("cell-8")] private RectTransform _cell8;
        [UIComponent("rod-page")] private RectTransform _rodPage;
        [UIComponent("dock-page")] private RectTransform _dockPage;
        [UIComponent("tabs")] private TextSegmentedControl _tabs;
        [UIParams] private BSMLParserParams _parserParams;
#pragma warning restore CS0649

        // Each row's options, built once so a row's value is always one of its own options
        private readonly List<object>[] _looks = Cosmetics.Slots
            .Select(s => Cosmetics.Looks.Select(l => (object)new LookOption { Slot = s, Look = l }).ToList()).ToArray();
        private readonly List<object>[] _skins = SkinRows.Select(k => Skin.OfKind(k).Cast<object>().ToList()).ToArray();
        private readonly List<object>[] _decors = DecorRows.Select(s => Decoration.For(s).Cast<object>().ToList()).ToArray();

        private Unlocks _unlocks;
        private CosmeticPrefs _cosmetics;
        private CosmeticDresser _dresser;
        // The slot the color picker is editing
        private CosmeticSlot _editing;
        private bool _dockTab;
        // Per Dock row: the skin shown (the one in use, or a locked one being looked at)
        private readonly Skin[] _browsingSkin = new Skin[2];
        // Per decoration row: the decoration shown (the one up, or a locked one being looked at)
        private readonly Decoration[] _browsingDecor = new Decoration[3];
        // The Dock row last browsed, whose skin the preview shows
        private object _lastDockItem;

        public void Setup(Unlocks unlocks, CosmeticPrefs cosmetics, CosmeticDresser dresser)
        {
            _unlocks = unlocks;
            _cosmetics = cosmetics;
            _dresser = dresser;
        }

        [UIValue("tabs")] private List<object> Tabs => new List<object> { Loc.Get("BF_UI_ROD_TAB"), Loc.Get("BF_UI_DOCK_TAB") };
        [UIValue("looks-0")] private List<object> Looks0 => _looks[0];
        [UIValue("looks-1")] private List<object> Looks1 => _looks[1];
        [UIValue("looks-2")] private List<object> Looks2 => _looks[2];
        [UIValue("looks-3")] private List<object> Looks3 => _looks[3];
        [UIValue("skins-0")] private List<object> Skins0 => _skins[0];
        [UIValue("skins-1")] private List<object> Skins1 => _skins[1];
        [UIValue("decors-0")] private List<object> Decors0 => _decors[0];
        [UIValue("decors-1")] private List<object> Decors1 => _decors[1];
        [UIValue("decors-2")] private List<object> Decors2 => _decors[2];

        [UIValue("look-0")] private object Look0 { get => LookValue(0); set => SetLookValue(value); }
        [UIValue("look-1")] private object Look1 { get => LookValue(1); set => SetLookValue(value); }
        [UIValue("look-2")] private object Look2 { get => LookValue(2); set => SetLookValue(value); }
        [UIValue("look-3")] private object Look3 { get => LookValue(3); set => SetLookValue(value); }
        [UIValue("skin-0")] private object Skin0 { get => SkinValue(0); set => SetSkinValue(0, value); }
        [UIValue("skin-1")] private object Skin1 { get => SkinValue(1); set => SetSkinValue(1, value); }
        [UIValue("decor-0")] private object Decor0 { get => DecorValue(0); set => SetDecorValue(0, value); }
        [UIValue("decor-1")] private object Decor1 { get => DecorValue(1); set => SetDecorValue(1, value); }
        [UIValue("decor-2")] private object Decor2 { get => DecorValue(2); set => SetDecorValue(2, value); }

        private object LookValue(int row)
        {
            var look = _cosmetics?.Look(Cosmetics.Slots[row]) ?? CosmeticLook.Default;
            return _looks[row].First(o => ((LookOption)o).Look == look);
        }

        private void SetLookValue(object value)
        {
            var option = (LookOption)value;
            if (!_unlocks.IsUnlocked(option.Slot)) return;
            _cosmetics.SetLook(option.Slot, option.Look);   // raises CosmeticsChanged: the rod, bobber and preview follow
            Refresh();
        }

        private object SkinValue(int row) => _browsingSkin[row] ?? _cosmetics?.CurrentSkin(SkinRows[row]) ?? Skin.Default(SkinRows[row]);

        private object DecorValue(int row) => _browsingDecor[row] ?? _cosmetics?.CurrentDecor(DecorRows[row]) ?? Decoration.Empty;

        /// <summary>Browses a spot's decorations: an unlocked one goes up at once, a locked one only previews.</summary>
        private void SetDecorValue(int row, object value)
        {
            var decoration = (Decoration)value;
            _browsingDecor[row] = decoration;
            _lastDockItem = decoration;
            if (_unlocks.IsUnlocked(decoration)) _cosmetics.SetDecor(DecorRows[row], decoration);   // the spot swaps on its next tick
            _dresser.PreviewDock(decoration);
        }

        /// <summary>Browses a dock piece's skins: an unlocked one is picked at once, a locked one only previews.</summary>
        private void SetSkinValue(int row, object value)
        {
            var skin = (Skin)value;
            _browsingSkin[row] = skin;
            _lastDockItem = skin;
            if (_unlocks.IsUnlocked(skin)) _cosmetics.SetSkin(skin);   // the dock piece swaps on its next tick
            _dresser.PreviewDock(skin);
        }

        /// <summary>A row's value text: the look or skin name, or grayed with its level while it's locked.</summary>
        [UIAction("format")]
        private string Format(object value)
        {
            if (_unlocks == null) return "";
            if (value is LookOption option)
            {
                string name = Cosmetics.LookName(option.Look);
                return _unlocks.IsUnlocked(option.Slot) ? name : $"<color={LockedHex}>{name} · {_unlocks.LockedLabel(Cosmetics.Unlockable(option.Slot))}</color>";
            }
            if (value is Decoration decoration)
                return _unlocks.IsUnlocked(decoration) ? decoration.Name : $"<color={LockedHex}>{decoration.Name} · {_unlocks.LockedLabel(decoration)}</color>";
            var skin = (Skin)value;
            return _unlocks.IsUnlocked(skin) ? skin.Name : $"<color={LockedHex}>{skin.Name} · {_unlocks.LockedLabel(skin)}</color>";
        }

        [UIAction("#post-parse")]
        private void PostParse()
        {
            foreach (var row in new[] { _row0, _row1, _row2, _row3, _row4, _row5, _row6, _row7, _row8 }) Pin(row, null, RowHeight);
            foreach (var setting in new ListSetting[] { _look0, _look1, _look2, _look3, _skin0, _skin1, _decor0, _decor1, _decor2 }) Pin(setting.transform, SettingWidth, RowHeight);
            foreach (var cell in new[] { _cell0, _cell1, _cell2, _cell3, _cell4, _cell5, _cell6, _cell7, _cell8 }) Pin(cell, CellWidth, RowHeight);
            foreach (var page in new[] { _rodPage, _dockPage }) Pin(page, null, PageHeight);
        }

        private static void Pin(Transform target, float? width, float height)
        {
            var layout = target.GetComponent<LayoutElement>() ?? target.gameObject.AddComponent<LayoutElement>();
            layout.layoutPriority = 2;
            layout.minHeight = layout.preferredHeight = height;
            layout.flexibleHeight = 0f;
            if (width is float w)
            {
                layout.minWidth = layout.preferredWidth = w;
                layout.flexibleWidth = 0f;
            }
        }

        protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            base.DidActivate(firstActivation, addedToHierarchy, screenSystemEnabling);
            if (_unlocks == null) return;
            // Opening the panel starts on the Rod tab, showing the skins in use
            for (int i = 0; i < SkinRows.Length; i++) _browsingSkin[i] = _cosmetics.CurrentSkin(SkinRows[i]);
            for (int i = 0; i < DecorRows.Length; i++) _browsingDecor[i] = _cosmetics.CurrentDecor(DecorRows[i]);
            _lastDockItem = null;
            _tabs.SelectCellWithNumber(0);
            ShowTab(false);
            _dresser.ShowPreview(true);
        }

        protected override void DidDeactivate(bool removedFromHierarchy, bool screenSystemDisabling)
        {
            base.DidDeactivate(removedFromHierarchy, screenSystemDisabling);
            _dresser?.PreviewCustom(_editing, null);
            _dresser?.PreviewDock(null);
            _dresser?.ShowPreview(false);
        }

        [UIAction("tab-selected")] private void OnTabSelected(SegmentedControl _, int index) => ShowTab(index == 1);

        private void ShowTab(bool dock)
        {
            _dockTab = dock;
            _rodPage.gameObject.SetActive(!dock);
            _dockPage.gameObject.SetActive(dock);
            // The turntable follows the tab: the rod, or the dock piece last browsed
            _dresser.PreviewDock(dock ? _lastDockItem ?? _browsingSkin[0] : null);
            Refresh();
        }

        [UIAction("color-0")] private void Color0() => OpenPicker(0);
        [UIAction("color-1")] private void Color1() => OpenPicker(1);
        [UIAction("color-2")] private void Color2() => OpenPicker(2);
        [UIAction("color-3")] private void Color3() => OpenPicker(3);
        [UIAction("journal")] private void OnJournal() => JournalClicked?.Invoke();

        [UIAction("reset")]
        private void OnReset()
        {
            _cosmetics.ResetCosmetics();
            for (int i = 0; i < SkinRows.Length; i++) _browsingSkin[i] = _cosmetics.CurrentSkin(SkinRows[i]);
            for (int i = 0; i < DecorRows.Length; i++) _browsingDecor[i] = _cosmetics.CurrentDecor(DecorRows[i]);
            _lastDockItem = null;
            if (_dockTab) _dresser.PreviewDock(_browsingSkin[0]);
            Refresh();
        }

        // The color picker: it reads this as it opens and sets it on Done
        [UIValue("picker-color")]
        private Color PickerColor
        {
            get => _cosmetics?.CustomColor(_editing) ?? Color.white;
            set => _cosmetics.SetCustomColor(_editing, value);
        }

        private void OpenPicker(int row)
        {
            _editing = Cosmetics.Slots[row];
            _parserParams.EmitEvent("show-picker");
        }

        // Dragging shows the color live on the rod and the preview
        [UIAction("picker-changed")] private void OnPickerChanged(Color color) => _dresser.PreviewCustom(_editing, color);

        [UIAction("picker-done")]
        private void OnPickerDone(Color color)
        {
            _dresser.PreviewCustom(_editing, null);
            Refresh();
        }

        [UIAction("picker-cancel")] private void OnPickerCancel() => _dresser.PreviewCustom(_editing, null);

        /// <summary>Redraws the rows (values, locks) and the color buttons.</summary>
        private void Refresh()
        {
            NotifyPropertyChanged(nameof(Look0));
            NotifyPropertyChanged(nameof(Look1));
            NotifyPropertyChanged(nameof(Look2));
            NotifyPropertyChanged(nameof(Look3));
            NotifyPropertyChanged(nameof(Skin0));
            NotifyPropertyChanged(nameof(Skin1));
            NotifyPropertyChanged(nameof(Decor0));
            NotifyPropertyChanged(nameof(Decor1));
            NotifyPropertyChanged(nameof(Decor2));

            var settings = new[] { _look0, _look1, _look2, _look3 };
            var buttons = new[] { _color0, _color1, _color2, _color3 };
            for (int i = 0; i < Cosmetics.Slots.Length; i++)
            {
                var slot = Cosmetics.Slots[i];
                settings[i].Interactable = _unlocks.IsUnlocked(slot);
                buttons[i].gameObject.SetActive(_cosmetics.Look(slot) == CosmeticLook.Custom);
                var swatch = buttons[i].GetComponentInChildren<TextMeshProUGUI>();
                if (swatch != null) swatch.color = _cosmetics.CustomColor(slot);
            }
        }
    }
}
