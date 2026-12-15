using System;
using System.Collections.Generic;
using BeatFisher.Fish;
using BeatSaberMarkupLanguage;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using BeatSaberMarkupLanguage.ViewControllers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeatFisher.UI
{
    /// <summary>
    /// The rod picker floating beside the rod container: ← name →, a 7-segment bar per stat (the middle segment is
    /// neutral; reds grow left for worse, greens right for better) and a description (wraps to two lines). Closed, it keeps the
    /// name and the bars.
    /// </summary>
    [ViewDefinition("BeatFisher.UI.RodRackView.bsml")]
    internal class RodRackViewController : BSMLAutomaticViewController
    {
        private const int Segments = RodStats.MaxRating - RodStats.MinRating + 1;
        private const float SegmentWidth = 3.4f;
        private const float SegmentHeight = 2.4f;
        private const float LabelWidth = 16f;
        // Text wider than this wraps onto a second line
        private const float DescriptionWidth = 48f;

        private static readonly Color LockedColor = new Color(0.5f, 0.55f, 0.62f);
        private static readonly Color DescriptionColor = new Color(0.78f, 0.84f, 0.9f);
        private static readonly Color Neutral = new Color(0.95f, 0.9f, 0.75f);
        private static readonly Color Unlit = new Color(0.2f, 0.26f, 0.33f);
        private static readonly Color LockedLit = new Color(0.4f, 0.44f, 0.5f);
        // Brighter / stronger further from the middle
        private static readonly Color[] Greens = { new Color(0.6f, 0.82f, 0.42f), new Color(0.48f, 0.88f, 0.36f), new Color(0.35f, 0.96f, 0.3f) };
        private static readonly Color[] Reds = { new Color(0.95f, 0.6f, 0.42f), new Color(0.95f, 0.43f, 0.32f), new Color(1f, 0.26f, 0.22f) };

        /// <summary>-1 for previous, +1 for next.</summary>
        public event Action<int> Cycle;
        /// <summary>A row picked in the drop-down list (an index into <see cref="RodType.All"/>).</summary>
        public event Action<int> Picked;

#pragma warning disable CS0649 // assigned by BSML
        [UIComponent("rod-name")] private ClickableText _name;
        [UIComponent("rod-list")] private CustomListTableData _list;
        [UIComponent("rod-desc")] private TextMeshProUGUI _description;
        [UIComponent("bar-0")] private RectTransform _bar0;
        [UIComponent("bar-1")] private RectTransform _bar1;
        [UIComponent("bar-2")] private RectTransform _bar2;
        [UIComponent("bar-3")] private RectTransform _bar3;
        [UIComponent("label-0")] private TextMeshProUGUI _label0;
        [UIComponent("label-1")] private TextMeshProUGUI _label1;
        [UIComponent("label-2")] private TextMeshProUGUI _label2;
        [UIComponent("label-3")] private TextMeshProUGUI _label3;
#pragma warning restore CS0649

        private HMUI.ImageView[][] _segments;
        private RodType _pending;
        private string _pendingLock;
        private bool _expanded = true;
        private bool _listOpen;
        private IReadOnlyList<PickerList.Row> _rows = Array.Empty<PickerList.Row>();
        private int _selected = -1;

        /// <summary>Full picker (container open) or just the rod name and its stats (closed). Closing also closes the list.</summary>
        [UIValue("expanded")]
        public bool Expanded
        {
            get => _expanded;
            set
            {
                if (_expanded == value) return;
                _expanded = value;
                if (!value) _listOpen = false;
                NotifyLayout();
            }
        }

        // The drop-down list stands in for the stat bars and description
        [UIValue("list-open")] private bool ListShown => _expanded && _listOpen;
        [UIValue("show-body")] private bool BodyShown => !ListShown;

        private void NotifyLayout()
        {
            NotifyPropertyChanged(nameof(Expanded));
            NotifyPropertyChanged(nameof(ListShown));
            NotifyPropertyChanged(nameof(BodyShown));
        }

        [UIAction("#post-parse")]
        private void PostParse()
        {
            // Pin every label to one width: left alone, each takes its text's width and the bars start at different spots
            foreach (var label in new[] { _label0, _label1, _label2, _label3 })
            {
                var layout = label.GetComponent<LayoutElement>() ?? label.gameObject.AddComponent<LayoutElement>();
                layout.layoutPriority = 2;   // above TextMeshPro's own (text-width) layout values
                layout.minWidth = layout.preferredWidth = LabelWidth;
                layout.flexibleWidth = 0f;
                label.enableWordWrapping = false;
                label.overflowMode = TextOverflowModes.Overflow;
            }
            // The description wraps instead of stretching the panel (as the tackle box's does)
            var descLayout = _description.GetComponent<LayoutElement>() ?? _description.gameObject.AddComponent<LayoutElement>();
            descLayout.layoutPriority = 2;
            descLayout.minWidth = descLayout.preferredWidth = DescriptionWidth;
            descLayout.flexibleWidth = 0f;

            var bars = new[] { _bar0, _bar1, _bar2, _bar3 };
            _segments = new HMUI.ImageView[bars.Length][];
            for (int row = 0; row < bars.Length; row++)
            {
                _segments[row] = new HMUI.ImageView[Segments];
                for (int i = 0; i < Segments; i++)
                    _segments[row][i] = CreateSegment(bars[row]);
            }
        }

        private static HMUI.ImageView CreateSegment(RectTransform parent)
        {
            var go = new GameObject("Segment", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var layout = go.AddComponent<LayoutElement>();
            layout.preferredWidth = SegmentWidth;
            layout.preferredHeight = SegmentHeight;
            var image = go.AddComponent<HMUI.ImageView>();   // ImageView follows the curved canvas; a plain Image stays flat
            image.sprite = Utilities.ImageResources.WhitePixel;
            image.material = Utilities.ImageResources.NoGlowMat;
            image.color = Unlit;
            image.raycastTarget = false;
            return image;
        }

        /// <param name="lockedNote">For a locked rod, e.g. "Locked · unlocks at Lv 10" (shown grayed in place of its description).</param>
        public void Show(RodType rod, string lockedNote = null)
        {
            _pending = rod;
            _pendingLock = lockedNote;
            if (_name == null || _segments == null) return;   // not parsed yet: applied on activation
            bool locked = lockedNote != null;
            _name.text = rod.Name;
            var color = locked ? LockedColor : rod.Reel;
            // ClickableText paints itself from these on hover, so set them rather than the color
            _name.DefaultColor = color;
            _name.HighlightColor = Color.Lerp(color, Color.white, 0.45f);
            _description.text = lockedNote ?? rod.Description;
            _description.color = locked ? LockedColor : DescriptionColor;
            for (int row = 0; row < RodStats.All.Count; row++)
                PaintBar(_segments[row], rod.Rating(RodStats.All[row]), locked);
        }

        private static void PaintBar(HMUI.ImageView[] bar, int rating, bool locked)
        {
            int middle = -RodStats.MinRating;   // index of the neutral segment
            for (int i = 0; i < bar.Length; i++)
            {
                int offset = i - middle;   // −3 … +3
                bool lit = offset == 0 || (rating > 0 && offset > 0 && offset <= rating) || (rating < 0 && offset < 0 && offset >= rating);
                Color color = !lit ? Unlit
                    : locked ? LockedLit
                    : offset == 0 ? Neutral
                    : offset > 0 ? Greens[offset - 1]
                    : Reds[-offset - 1];
                bar[i].color = color;
            }
        }

        protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            base.DidActivate(firstActivation, addedToHierarchy, screenSystemEnabling);
            if (_pending != null) Show(_pending, _pendingLock);
        }

        /// <summary>The drop-down list's rows, with the rod on display selected.</summary>
        public void SetList(IReadOnlyList<PickerList.Row> rows, int selected)
        {
            _rows = rows;
            _selected = selected;
            if (_list != null && ListShown) PickerList.Fill(_list, _rows, _selected);
        }

        [UIAction("prev")] private void OnPrev() => Cycle?.Invoke(-1);
        [UIAction("next")] private void OnNext() => Cycle?.Invoke(1);

        [UIAction("toggle-list")]
        private void OnToggleList()
        {
            if (!_expanded) return;
            _listOpen = !_listOpen;
            NotifyLayout();
            if (_listOpen) PickerList.Fill(_list, _rows, _selected);
        }

        [UIAction("list-picked")]
        private void OnListPicked(HMUI.TableView table, int index)
        {
            _listOpen = false;
            NotifyLayout();
            Picked?.Invoke(index);
        }
    }
}
