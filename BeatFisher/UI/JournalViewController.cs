using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BeatFisher.Content;
using BeatFisher.Data;
using BeatFisher.Fish;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using BeatSaberMarkupLanguage.ViewControllers;
using HMUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeatFisher.UI
{
    /// <summary>
    /// The fishing journal. Journal tab: the species log, families as tiles, then a family's variants, then every map
    /// caught as that variant (heaviest first). Recent tab: landed fish, newest first. Fish that got away never show.
    /// Selecting a fish raises <see cref="EntrySelected"/> so its details (with Keep / Play) can show beside the list.
    /// </summary>
    [ViewDefinition("BeatFisher.UI.JournalView.bsml")]
    internal class JournalViewController : BSMLAutomaticViewController
    {
        private const int MaxEntries = 150;
        private const int CoversAhead = 40;
        private const string Dot = "  ·  ";
        private const int TileColumns = 5;
        private const float PageWidth = 100f;
        private const float PageHeight = 50f;

        private enum Tab { Journal, Recent }

        private CatchHistory _history;
        private JournalCovers _covers;

        private Tab _tab = Tab.Journal;
        /// <summary>The record behind each list row (null for an uncaught variant).</summary>
        private List<CatchRecord> _shown = new List<CatchRecord>();
        private CatchRecord _selected;
        /// <summary>Journal: the family whose variants are listed, or null on the tiles.</summary>
        private FishFamily _family;
        /// <summary>Journal: the variant whose catches are listed, or null.</summary>
        private FishVariant _variant;
        /// <summary>Journal: listing the older catches from before the species log.</summary>
        private bool _unidentified;
        /// <summary>Variant page: the variant behind each row.</summary>
        private List<FishVariant> _variantRows = new List<FishVariant>();

        /// <summary>One per family, plus the Unidentified tile last.</summary>
        private readonly List<FamilyTile> _tiles = Enumerable.Range(0, Species.Families.Count + 1).Select(_ => new FamilyTile()).ToList();

#pragma warning disable CS0649 // assigned by BSML
        [UIComponent("list")] private CustomListTableData _list;
        [UIComponent("list-box")] private RectTransform _listBox;
        [UIComponent("tiles")] private RectTransform _tilesGrid;
        [UIComponent("header")] private TextMeshProUGUI _header;
        [UIComponent("empty")] private TextMeshProUGUI _empty;
        [UIComponent("back-button")] private Button _backButton;
#pragma warning restore CS0649

        [UIValue("filters")] private List<object> Filters => new List<object> { Loc.Get("BF_UI_JOURNAL"), Loc.Get("BF_UI_RECENT") };
        [UIValue("family-tiles")] private List<object> FamilyTiles => _tiles.Cast<object>().ToList();

        /// <summary>A fish was selected (null: nothing is, e.g. after changing tab).</summary>
        public event Action<CatchRecord> EntrySelected;
        /// <summary>The Customize button: swap this panel for the Customize one.</summary>
        public event Action CustomizeClicked;

        [UIAction("customize")] private void OnCustomize() => CustomizeClicked?.Invoke();

        public void Setup(CatchHistory history, JournalCovers covers)
        {
            _history = history;
            _covers = covers;
            foreach (var tile in _tiles) tile.Clicked += OnTileClicked;
        }

        [UIAction("#post-parse")]
        private void PostParse()
        {
            // Left to itself the grid picks a near-square column count (3 × 3), which grew it over the tabs and blocked their clicks
            var grid = _tilesGrid.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = TileColumns;
            // ...and hold the grid and the list to one size above their own reports: it can't grow over the tabs, and
            // swapping between them doesn't change the panel's height (it's centered, so that shifted the tabs)
            PinSize(_tilesGrid);
            PinSize(_listBox);
            // Labels never take clicks, so one sitting near the tabs can't swallow them
            _header.raycastTarget = _empty.raycastTarget = false;
            foreach (var tile in _tiles) tile.PostParse();
        }

        private static void PinSize(RectTransform rect)
        {
            var layout = rect.GetComponent<LayoutElement>() ?? rect.gameObject.AddComponent<LayoutElement>();
            layout.layoutPriority = 2;
            layout.minWidth = layout.preferredWidth = PageWidth;
            layout.minHeight = layout.preferredHeight = PageHeight;
        }

        protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            base.DidActivate(firstActivation, addedToHierarchy, screenSystemEnabling);
            if (_history == null) return;
            _history.Changed += OnHistoryChanged;
            _covers.Loaded += OnCoverLoaded;
            Refresh();
        }

        protected override void DidDeactivate(bool removedFromHierarchy, bool screenSystemDisabling)
        {
            base.DidDeactivate(removedFromHierarchy, screenSystemDisabling);
            if (_history == null) return;
            _history.Changed -= OnHistoryChanged;
            _covers.Loaded -= OnCoverLoaded;
            _covers.ClearQueue();
        }

        [UIAction("filter-selected")]
        private void OnFilterSelected(SegmentedControl _, int index)
        {
            _tab = (Tab)index;
            _family = null;
            _variant = null;
            _unidentified = false;
            Refresh();
        }

        [UIAction("back")]
        private void OnBack()
        {
            if (_variant != null)
                _variant = null;
            else
            {
                _family = null;
                _unidentified = false;
            }
            Refresh();
        }

        private void OnTileClicked(FamilyTile tile)
        {
            if (!tile.Caught) return;
            if (tile.Family == null) _unidentified = true;
            else _family = tile.Family;
            Refresh();
        }

        [UIAction("entry-selected")]
        private void OnEntrySelected(TableView _, int index)
        {
            if (_tab == Tab.Journal && _family != null && _variant == null)
            {
                // Variant page: open the variant's catches (an uncaught one has none)
                var variant = index >= 0 && index < _variantRows.Count ? _variantRows[index] : null;
                if (variant == null || _shown[index] == null)
                {
                    _list.TableView.ClearSelection();
                    return;
                }
                _variant = variant;
                Refresh();
                return;
            }

            Select(index >= 0 && index < _shown.Count ? _shown[index] : null);
        }

        /// <summary>Drops the selection without raising <see cref="EntrySelected"/> (the details card was closed, or opened from elsewhere).</summary>
        public void ClearSelection()
        {
            _selected = null;
            if (_list != null) _list.TableView.ClearSelection();
        }

        private void Select(CatchRecord record)
        {
            if (record == null) _list.TableView.ClearSelection();
            _selected = record;
            EntrySelected?.Invoke(record);
        }

        /// <summary>Rebuilds the page from the top with nothing selected (after changing tab or page).</summary>
        private void Refresh()
        {
            if (_list == null) return;
            Rebuild();
            if (_list.Data.Count > 0) _list.TableView.ScrollToCellWithIdx(0, TableView.ScrollPositionType.Beginning, false);
            Select(null);
        }

        /// <summary>A record was added or grabbed: rebuild in place and keep the selected fish selected.</summary>
        private void OnHistoryChanged()
        {
            if (_list == null) return;
            var selected = _selected;
            Rebuild();
            int index = selected == null ? -1 : _shown.IndexOf(selected);
            if (index >= 0)
                _list.TableView.SelectCellWithIdx(index, false);
            else if (selected != null)
                Select(null);
        }

        private void Rebuild()
        {
            _shown = new List<CatchRecord>();
            _variantRows = new List<FishVariant>();
            _list.Data = new List<CustomListTableData.CustomCellInfo>();

            bool onTiles = _tab == Tab.Journal && _family == null && !_unidentified;
            if (_tab == Tab.Recent) ShowRecent();
            else ShowJournal(onTiles);

            _tilesGrid.gameObject.SetActive(onTiles);
            _listBox.gameObject.SetActive(!onTiles);
            _list.TableView.ReloadData();
            _backButton.gameObject.SetActive(_tab == Tab.Journal && !onTiles);

            _covers.ClearQueue();
            var wanted = onTiles ? _tiles.Select(t => t.Record) : _shown;
            foreach (var r in wanted.Where(r => r != null).Take(CoversAhead))
            {
                var map = r.ToMapRef();
                _covers.Request(map.Hash, map.CoverUrl);
            }
        }

        private void ShowRecent()
        {
            _shown = _history.Records.Reverse().Where(r => r.Landed).Take(MaxEntries).ToList();
            _list.Data = _shown.Select(r => new CustomListTableData.CustomCellInfo(r.SongName, Subtext(r, species: true), Cover(r))).ToList();
            _header.text = "";
            _empty.text = _shown.Count > 0 ? "" : Loc.Get("BF_JOURNAL_EMPTY");
        }

        /// <summary>The species log, one page of it: the family tiles, a family's variants, or one variant's catches.</summary>
        private void ShowJournal(bool onTiles)
        {
            var landed = _history.Records.Where(r => r.Landed).ToList();
            var byVariant = new Dictionary<FishVariant, List<CatchRecord>>();
            foreach (var record in landed.Where(r => r.Species != null))
            {
                if (!byVariant.TryGetValue(record.Species, out var list)) byVariant[record.Species] = list = new List<CatchRecord>();
                list.Add(record);
            }

            if (_unidentified || _variant != null)
            {
                // One variant's catches: each map once, at its heaviest
                var catches = _unidentified ? landed.Where(r => r.Species == null)
                    : byVariant.TryGetValue(_variant, out var found) ? found : Enumerable.Empty<CatchRecord>();
                _shown = BestPerMap(catches);
                _list.Data = _shown.Select(r => new CustomListTableData.CustomCellInfo(r.SongName, Subtext(r, species: false), Cover(r))).ToList();
                _header.text = _unidentified ? Loc.Get("BF_UI_UNIDENTIFIED") : _variant.Name;
                _empty.text = _unidentified ? Loc.Get("BF_JOURNAL_BEFORE_LOG", ("fish", Count(_shown.Count))) : Count(_shown.Count);
                return;
            }

            if (_family != null)
            {
                foreach (var variant in _family.Variants)
                {
                    _variantRows.Add(variant);
                    if (byVariant.TryGetValue(variant, out var catches))
                    {
                        var best = BestPerMap(catches);
                        _shown.Add(best[0]);
                        _list.Data.Add(new CustomListTableData.CustomCellInfo(variant.Name,
                            $"{variant.Hint}{Dot}{Loc.Get("BF_JOURNAL_CAUGHT", ("n", best.Count))}{Dot}{Loc.Get("BF_JOURNAL_BEST", ("weight", Loc.Kg(best[0].WeightKg)))}", Cover(best[0])));
                    }
                    else
                    {
                        _shown.Add(null);
                        _list.Data.Add(new CustomListTableData.CustomCellInfo("???", $"{variant.Hint}{Dot}{Loc.Get("BF_JOURNAL_NOT_CAUGHT")}"));
                    }
                }
                int found = _family.Variants.Count(byVariant.ContainsKey);
                _header.text = FamilyName(_family);
                _empty.text = $"{Loc.Get("BF_UI_VARIANTS")} {found} / {_family.Variants.Count}";
                return;
            }

            // The tiles
            int familiesFound = 0;
            for (int i = 0; i < Species.Families.Count; i++)
            {
                var family = Species.Families[i];
                var catches = BestPerMap(family.Variants.Where(byVariant.ContainsKey).SelectMany(v => byVariant[v]));
                int found = family.Variants.Count(byVariant.ContainsKey);
                if (catches.Count > 0) familiesFound++;
                var record = catches.FirstOrDefault();
                _tiles[i].Set(family, record, catches.Count > 0 ? FamilyName(family) : "???",
                    catches.Count > 0 ? $"{found} / {family.Variants.Count}" : family.StyleName,
                    catches.Count > 0 ? $"{family.StyleName}{Dot}{Loc.Get("BF_JOURNAL_CAUGHT", ("n", catches.Count))}{Dot}{Loc.Get("BF_JOURNAL_BEST", ("weight", Loc.Kg(record.WeightKg)))}" : Loc.Get("BF_JOURNAL_STYLE_NOT_CAUGHT", ("style", family.StyleName)),
                    Cover(record));
            }

            var older = BestPerMap(landed.Where(r => r.Species == null));
            var unidentifiedTile = _tiles[_tiles.Count - 1];
            unidentifiedTile.Set(null, older.FirstOrDefault(), Loc.Get("BF_UI_UNIDENTIFIED"), Count(older.Count), Loc.Get("BF_JOURNAL_BEFORE_LOG_HINT"), Cover(older.FirstOrDefault()));
            unidentifiedTile.SetVisible(older.Count > 0);

            _header.text = "";
            _empty.text = $"{Loc.Get("BF_UI_SPECIES")} {familiesFound} / {Species.Families.Count}{Dot}{Loc.Get("BF_UI_VARIANTS")} {byVariant.Count} / {Species.Variants.Count}";
        }

        private static string FamilyName(FishFamily family) => family.StyleTag == null ? family.Label : family.BaseFish;

        private static string Count(int maps) => Loc.Count("BF_JOURNAL_FISH", maps);

        /// <summary>Each map once (a repeat catch keeps its heaviest), heaviest first.</summary>
        private static List<CatchRecord> BestPerMap(IEnumerable<CatchRecord> catches) =>
            catches.GroupBy(r => (r.Hash ?? r.Key ?? r.SongName ?? "").ToLowerInvariant())
                .Select(g => g.OrderByDescending(r => r.WeightKg).First())
                .OrderByDescending(r => r.WeightKg)
                .ToList();

        private Sprite Cover(CatchRecord r) => r != null && _covers.TryGet(r.Hash ?? "", out var sprite) ? sprite : null;

        private void OnCoverLoaded(string hash)
        {
            if (_list == null) return;
            foreach (var tile in _tiles)
                if (tile.Record?.Hash == hash) tile.SetCover(Cover(tile.Record));

            bool changed = false;
            for (int i = 0; i < _shown.Count && i < _list.Data.Count; i++)
            {
                if (_shown[i]?.Hash != hash) continue;
                _list.Data[i].Icon = Cover(_shown[i]);
                changed = true;
            }
            if (changed) _list.TableView.RefreshCellsContent();
        }

        // The song-list cell's subtitle doesn't render rich text, so this stays plain
        private static string Subtext(CatchRecord r, bool species)
        {
            string weight = Loc.Kg(r.WeightKg);
            if (r.TraitKind != FishTrait.None) weight += $" {FishTraits.Name(r.TraitKind)}";
            var parts = new List<string> { $"[{r.Mapper}]", weight };
            if (species && r.Species != null) parts.Add(r.Species.Name);
            parts.Add(Loc.Date(r.Time.ToLocalTime(), "BF_FMT_DATE_SHORT"));
            return string.Join(Dot, parts);
        }

        /// <summary>One family's tile on the journal's first page: its biggest catch's cover, name and progress.</summary>
        private class FamilyTile
        {
            private static readonly Color Undiscovered = new Color(0.1f, 0.2f, 0.3f);
            private static readonly Color Loading = new Color(0.18f, 0.33f, 0.45f);
            private static readonly Color Hover = new Color(0.6f, 0.85f, 1f);
            private const float TextWidth = 18f;

            public event Action<FamilyTile> Clicked;
            /// <summary>Null for the Unidentified tile.</summary>
            public FishFamily Family { get; private set; }
            /// <summary>The biggest catch, null while nothing is caught.</summary>
            public CatchRecord Record { get; private set; }
            public bool Caught => Record != null;

#pragma warning disable CS0649 // assigned by BSML
            [UIComponent("tile")] private RectTransform _root;
            [UIComponent("tile-image")] private ClickableImage _image;
            [UIComponent("tile-name")] private TextMeshProUGUI _name;
            [UIComponent("tile-sub")] private TextMeshProUGUI _sub;
#pragma warning restore CS0649

            public void PostParse()
            {
                // Pin the name's width above TextMeshPro's own preferred width (TextMeshPro reports its unwrapped width at priority 1); without this a long name stretches the tile
                var layout = _name.GetComponent<LayoutElement>() ?? _name.gameObject.AddComponent<LayoutElement>();
                layout.layoutPriority = 2;
                layout.minWidth = layout.preferredWidth = TextWidth;
                layout.flexibleWidth = 0f;
                _name.raycastTarget = _sub.raycastTarget = false;
            }

            public void Set(FishFamily family, CatchRecord record, string name, string sub, string hint, Sprite cover)
            {
                Family = family;
                Record = record;
                if (_name == null) return;
                _name.text = name;
                _name.color = Caught ? Color.white : new Color(0.62f, 0.7f, 0.78f);
                _sub.text = sub;
                var hover = _image.GetComponent<HoverHint>();
                if (hover != null) hover.text = hint;
                SetCover(cover);
            }

            public void SetCover(Sprite cover)
            {
                if (_image == null) return;
                _image.sprite = Caught ? cover : null;
                var color = !Caught ? Undiscovered : cover == null ? Loading : Color.white;
                _image.DefaultColor = color;
                _image.HighlightColor = Caught ? Hover : color;
            }

            public void SetVisible(bool visible)
            {
                if (_root != null) _root.gameObject.SetActive(visible);
            }

            [UIAction("clicked")] private void OnClicked() => Clicked?.Invoke(this);
        }
    }
}
