using System;
using System.Collections.Generic;
using BeatFisher.Fish;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using BeatSaberMarkupLanguage.ViewControllers;
using HMUI;
using TMPro;

namespace BeatFisher.UI
{
    /// <summary>
    /// The small bait picker floating above the tackle box. Tapping the bait's name drops down a list of every bait;
    /// with the Genre Lure shown, a second row picks its genre (tap it for a list of genres).
    /// </summary>
    [ViewDefinition("BeatFisher.UI.TackleBoxView.bsml")]
    internal class TackleBoxViewController : BSMLAutomaticViewController
    {
        /// <summary>-1 for previous, +1 for next.</summary>
        public event Action<int> Cycle;
        /// <summary>A bait picked in the drop-down list (an index into <see cref="Bait.All"/>).</summary>
        public event Action<int> Picked;
        /// <summary>The genre row's arrows: -1 for previous, +1 for next.</summary>
        public event Action<int> GenreCycle;
        /// <summary>A genre picked in the drop-down list (an index into <see cref="Species.Genres"/>).</summary>
        public event Action<int> GenrePicked;

#pragma warning disable CS0649 // assigned by BSML
        [UIComponent("bait-name")] private ClickableText _name;
        [UIComponent("genre-name")] private ClickableText _genreName;
        [UIComponent("bait-desc")] private TextMeshProUGUI _description;
        [UIComponent("bait-list")] private CustomListTableData _list;
#pragma warning restore CS0649

        private static readonly UnityEngine.Color LockedColor = PickerList.LockedColor;
        private static readonly UnityEngine.Color GenreColor = new UnityEngine.Color(0.85f, 0.9f, 0.95f);

        private enum ListMode { Closed, Baits, Genres }

        private Bait _pending;
        private string _pendingLock;
        private string _pendingGenre;
        private bool _expanded = true;
        private ListMode _listMode;
        private IReadOnlyList<PickerList.Row> _baitRows = Array.Empty<PickerList.Row>();
        private int _baitSelected = -1;
        private IReadOnlyList<PickerList.Row> _genreRows = Array.Empty<PickerList.Row>();
        private int _genreSelected = -1;

        /// <summary>Full picker (lid open) or just the bait name (lid closed). Closing also closes the list.</summary>
        [UIValue("expanded")]
        public bool Expanded
        {
            get => _expanded;
            set
            {
                if (_expanded == value) return;
                _expanded = value;
                if (!value) _listMode = ListMode.Closed;
                NotifyLayout();
            }
        }

        /// <summary>Whether the drop-down list is showing (in place of the description).</summary>
        public bool ListOpen => ListShown;

        [UIValue("list-open")] private bool ListShown => _expanded && _listMode != ListMode.Closed;
        [UIValue("show-body")] private bool BodyShown => _expanded && _listMode == ListMode.Closed;
        // The bait list stands in for the genre row too; the genre list drops down under it
        [UIValue("show-genre")] private bool GenreShown => _expanded && _pendingGenre != null && _listMode != ListMode.Baits;

        private void NotifyLayout()
        {
            NotifyPropertyChanged(nameof(Expanded));
            NotifyPropertyChanged(nameof(ListShown));
            NotifyPropertyChanged(nameof(BodyShown));
            NotifyPropertyChanged(nameof(GenreShown));
        }

        // Text wider than this wraps onto a second line instead of stretching the panel
        private const float DescriptionWidth = 44f;

        [UIAction("#post-parse")]
        private void PostParse()
        {
            // TextMeshPro reports its unwrapped width as its preferred width, which beat the BSML preferred-width and let a long
            // description (the Steady Worm's) stretch the panel past its rounded corners; pin it above TextMeshPro's priority
            var layout = _description.GetComponent<UnityEngine.UI.LayoutElement>() ?? _description.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            layout.layoutPriority = 2;
            layout.minWidth = layout.preferredWidth = DescriptionWidth;
            layout.flexibleWidth = 0f;
            _genreName.DefaultColor = GenreColor;
            _genreName.HighlightColor = UnityEngine.Color.white;
        }

        /// <param name="lockedNote">For a bait that can't be used, e.g. "Locked · unlocks at Lv 9" (shown grayed in place of its description).</param>
        /// <param name="genre">The genre row's text (the Genre Lure's genre), or null to hide the row.</param>
        public void Show(Bait bait, string lockedNote = null, string genre = null)
        {
            _pending = bait;
            _pendingLock = lockedNote;
            bool genreChanged = (_pendingGenre == null) != (genre == null);
            _pendingGenre = genre;
            // Arrowing off the Genre Lure takes its genre list with it
            if (genre == null && _listMode == ListMode.Genres)
            {
                _listMode = ListMode.Closed;
                genreChanged = true;
            }
            if (genreChanged) NotifyLayout();
            if (_name == null) return;   // not parsed yet: applied on activation
            _name.text = bait.Name;
            var color = lockedNote == null ? bait.Color : LockedColor;
            // ClickableText paints itself from these on hover, so set them rather than the color
            _name.DefaultColor = color;
            _name.HighlightColor = UnityEngine.Color.Lerp(color, UnityEngine.Color.white, 0.45f);
            _genreName.text = genre ?? "";
            _description.text = lockedNote ?? bait.Description;
            _description.color = lockedNote == null ? new UnityEngine.Color(0.78f, 0.84f, 0.9f) : LockedColor;
        }

        /// <summary>The bait list's rows, with the bait on display selected.</summary>
        public void SetList(IReadOnlyList<PickerList.Row> rows, int selected)
        {
            _baitRows = rows;
            _baitSelected = selected;
            if (_list != null && _listMode == ListMode.Baits) PickerList.Fill(_list, _baitRows, _baitSelected);
        }

        /// <summary>The genre list's rows, with the Genre Lure's genre selected.</summary>
        public void SetGenreList(IReadOnlyList<PickerList.Row> rows, int selected)
        {
            _genreRows = rows;
            _genreSelected = selected;
            if (_list != null && _listMode == ListMode.Genres) PickerList.Fill(_list, _genreRows, _genreSelected);
        }

        protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            base.DidActivate(firstActivation, addedToHierarchy, screenSystemEnabling);
            if (_pending != null) Show(_pending, _pendingLock, _pendingGenre);
        }

        [UIAction("prev")] private void OnPrev() => Cycle?.Invoke(-1);
        [UIAction("next")] private void OnNext() => Cycle?.Invoke(1);
        [UIAction("genre-prev")] private void OnGenrePrev() => GenreCycle?.Invoke(-1);
        [UIAction("genre-next")] private void OnGenreNext() => GenreCycle?.Invoke(1);

        [UIAction("toggle-list")] private void OnToggleList() => ToggleList(ListMode.Baits);
        [UIAction("toggle-genre-list")] private void OnToggleGenreList() => ToggleList(ListMode.Genres);

        private void ToggleList(ListMode mode)
        {
            if (!_expanded) return;
            _listMode = _listMode == mode ? ListMode.Closed : mode;
            NotifyLayout();
            if (_listMode == ListMode.Baits) PickerList.Fill(_list, _baitRows, _baitSelected);
            else if (_listMode == ListMode.Genres) PickerList.Fill(_list, _genreRows, _genreSelected);
        }

        [UIAction("list-picked")]
        private void OnListPicked(TableView table, int index)
        {
            var mode = _listMode;
            _listMode = ListMode.Closed;
            NotifyLayout();
            if (mode == ListMode.Genres) GenrePicked?.Invoke(index);
            else Picked?.Invoke(index);
        }
    }
}
