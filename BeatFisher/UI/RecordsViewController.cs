using System;
using System.Collections.Generic;
using System.Linq;
using BeatFisher.Content;
using BeatFisher.Core;
using BeatFisher.Data;
using BeatFisher.Fish;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using BeatSaberMarkupLanguage.ViewControllers;
using BeatSaberMarkupLanguage;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeatFisher.UI
{
    /// <summary>
    /// The angler's level, totals and personal bests from the catch history. The bests show their map's cover and
    /// open that fish's details when clicked (<see cref="BestSelected"/>).
    /// </summary>
    [ViewDefinition("BeatFisher.UI.RecordsView.bsml")]
    internal class RecordsViewController : BSMLAutomaticViewController
    {
        private static readonly Color XpTrackColor = new Color(0.2f, 0.32f, 0.45f);
        private static readonly Color XpFillColor = new Color(1f, 0.82f, 0.4f);

        private CatchHistory _history;
        private Angler _angler;
        private ModeRules _mode;
        private Unlocks _unlocks;
        private JournalCovers _covers;

        /// <summary>Biggest catch, toughest fight won, longest fight (null while there's none).</summary>
        private readonly CatchRecord[] _best = new CatchRecord[3];
        private ClickableImage[] _bestImages;
        private TextMeshProUGUI[] _bestTexts;

#pragma warning disable CS0649 // assigned by BSML
        [UIComponent("labels")] private TextMeshProUGUI _labels;
        [UIComponent("values")] private TextMeshProUGUI _values;
        [UIComponent("level")] private TextMeshProUGUI _level;
        [UIComponent("xp")] private TextMeshProUGUI _xp;
        [UIComponent("xp-track")] private RectTransform _xpTrack;
        [UIComponent("next-unlock")] private TextMeshProUGUI _nextUnlock;
        [UIComponent("collection")] private TextMeshProUGUI _collection;
        [UIComponent("traits")] private TextMeshProUGUI _traits;
        [UIComponent("gear")] private TextMeshProUGUI _gear;
        [UIComponent("best-0-image")] private ClickableImage _best0Image;
        [UIComponent("best-1-image")] private ClickableImage _best1Image;
        [UIComponent("best-2-image")] private ClickableImage _best2Image;
        [UIComponent("best-0-text")] private TextMeshProUGUI _best0Text;
        [UIComponent("best-1-text")] private TextMeshProUGUI _best1Text;
        [UIComponent("best-2-text")] private TextMeshProUGUI _best2Text;
#pragma warning restore CS0649

        /// <summary>A personal best was clicked: show that fish's details.</summary>
        public event Action<CatchRecord> BestSelected;

        public void Setup(CatchHistory history, Angler angler, ModeRules mode, Unlocks unlocks, JournalCovers covers)
        {
            _history = history;
            _angler = angler;
            _mode = mode;
            _unlocks = unlocks;
            _covers = covers;
        }

        [UIAction("#post-parse")]
        private void PostParse()
        {
            _bestImages = new[] { _best0Image, _best1Image, _best2Image };
            _bestTexts = new[] { _best0Text, _best1Text, _best2Text };
            foreach (var text in _bestTexts) text.raycastTarget = false;
        }

        protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            base.DidActivate(firstActivation, addedToHierarchy, screenSystemEnabling);
            if (_history == null) return;
            _history.Changed += Refresh;
            _angler.XpGained += OnXpGained;
            _covers.Loaded += OnCoverLoaded;
            Refresh();
        }

        protected override void DidDeactivate(bool removedFromHierarchy, bool screenSystemDisabling)
        {
            base.DidDeactivate(removedFromHierarchy, screenSystemDisabling);
            if (_history != null) _history.Changed -= Refresh;
            if (_angler != null) _angler.XpGained -= OnXpGained;
            if (_covers != null) _covers.Loaded -= OnCoverLoaded;
        }

        private void OnXpGained(XpGain gain) => Refresh();

        private void Refresh()
        {
            if (_labels == null) return;

            if (_mode.IsFreePlay)
            {
                // Free Play earns nothing: no level to show, just which journal this is
                _level.text = $"<color=#7fe0ff>{Loc.Get("BF_UI_FREE_PLAY")}</color>";
                _xpTrack.gameObject.SetActive(false);
                _xp.text = "";
                _nextUnlock.text = "";
            }
            else
            {
                int level = _angler.Level;
                _level.text = Loc.Get("BF_UI_LEVEL_TITLE", ("level", level), ("title", $"<color=#ffd166>{_angler.Title}</color>"));
                _xpTrack.gameObject.SetActive(true);
                float progress = _angler.XpForNextLevel > 0 ? (float)_angler.XpIntoLevel / _angler.XpForNextLevel : 0f;
                SetXpBar(progress);
                _xp.text = Loc.Get("BF_RECORDS_XP", ("into", _angler.XpIntoLevel), ("need", _angler.XpForNextLevel), ("next", level + 1)) + "   ·   " +
                    Loc.Get("BF_RECORDS_XP_TOTAL", ("xp", _angler.TotalXp));
                // Something to aim for
                var next = _unlocks.NextUnlock;
                int extras = _unlocks.NextUnlockExtras;
                _nextUnlock.text = next is var (kind, name, color, unlockLevel)
                    ? Loc.Get("BF_RECORDS_NEXT_UNLOCK", ("level", unlockLevel), ("name", $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{name}</color>"), ("kind", kind)) +
                      (extras > 0 ? " " + Loc.Get("BF_RECORDS_MORE", ("n", extras)) : "")
                    : "";
            }

            var all = _history.Records;
            var landed = all.Where(r => r.Landed).ToList();
            int escaped = all.Count(r => r.Outcome == CatchOutcome.Escaped);
            int missed = all.Count(r => r.Outcome == CatchOutcome.Missed);
            int spooked = all.Count(r => r.Outcome == CatchOutcome.Spooked);
            int keptOrPlayed = all.Count(r => r.Outcome == CatchOutcome.Kept || r.Outcome == CatchOutcome.Played || r.GrabbedLater);
            int released = all.Count(r => r.Outcome == CatchOutcome.Released && !r.GrabbedLater);
            int fights = landed.Count + escaped;

            // Catch streak: landed fish in a row. A lost fight or a missed bite breaks it; a spook doesn't (nothing was hooked)
            int streak = 0, bestStreak = 0;
            foreach (var r in all)
            {
                if (r.Landed) bestStreak = Math.Max(bestStreak, ++streak);
                else if (r.Outcome == CatchOutcome.Escaped || r.Outcome == CatchOutcome.Missed) streak = 0;
            }
            int days = all.Select(r => r.Time.ToLocalTime().Date).Distinct().Count();

            var rows = new (string label, string value)[]
            {
                (Loc.Get("BF_RECORDS_LANDED"), landed.Count.ToString()),
                (Loc.Get("BF_RECORDS_KEPT"), keptOrPlayed.ToString()),
                (Loc.Get("BF_RECORDS_RELEASED"), released.ToString()),
                (Loc.Get("BF_RECORDS_ESCAPED"), escaped.ToString()),
                (Loc.Get("BF_RECORDS_MISSED"), missed.ToString()),
                (Loc.Get("BF_RECORDS_SPOOKED"), spooked.ToString()),
                (Loc.Get("BF_RECORDS_FIGHTS_WON"), fights > 0 ? Loc.Get("BF_FMT_PERCENT", ("n", Mathf.RoundToInt(100f * landed.Count / fights))) : "-"),
                (Loc.Get("BF_RECORDS_TOTAL_WEIGHT"), Loc.Kg(landed.Sum(r => r.WeightKg))),
                (Loc.Get("BF_RECORDS_STREAK"), bestStreak > 0 ? $"{streak} <color=#9fb3c8>{Loc.Get("BF_RECORDS_STREAK_BEST", ("n", bestStreak))}</color>" : "-"),
                (Loc.Get("BF_RECORDS_DAYS"), days.ToString()),
            };
            _labels.text = string.Join("\n", rows.Select(r => $"<color=#c8d6e5>{r.label}</color>"));
            _values.text = string.Join("\n", rows.Select(r => r.value));

            // Personal bests, each with its cover; clicking one opens its details
            var timed = landed.Where(r => r.FightSeconds.HasValue).ToList();
            SetBest(0, Loc.Get("BF_RECORDS_BIGGEST"), landed.OrderByDescending(r => r.WeightKg).FirstOrDefault(), r => FishSize.Label(r.WeightKg));
            SetBest(1, Loc.Get("BF_RECORDS_TOUGHEST"), landed.OrderByDescending(r => r.FishDifficulty).FirstOrDefault(),
                r => $"<color=#ffd166>{r.FishDifficulty * 100f:0}/100</color>");
            SetBest(2, Loc.Get("BF_RECORDS_LONGEST"), timed.OrderByDescending(r => r.FightSeconds.Value).FirstOrDefault(),
                r => $"{(int)r.FightSeconds.Value / 60}:{(int)r.FightSeconds.Value % 60:00}");

            var variants = landed.Select(r => r.Species).Where(v => v != null).Distinct().ToList();
            int families = variants.Select(v => v.Family).Distinct().Count();
            _collection.text = $"<color=#9fb3c8>{Loc.Get("BF_UI_SPECIES")}</color> {families} / {Species.Families.Count}{Dot}" +
                $"<color=#9fb3c8>{Loc.Get("BF_UI_VARIANTS")}</color> {variants.Count} / {Species.Variants.Count}";

            var traits = landed.Where(r => r.TraitKind != FishTrait.None).GroupBy(r => r.TraitKind)
                .OrderByDescending(g => g.Count()).Select(g => $"{FishTraits.Colored(g.Key)} {g.Count()}").ToList();
            _traits.text = traits.Count > 0 ? $"<color=#9fb3c8>{Loc.Get("BF_UI_TRAITS")}</color> " + string.Join(Dot, traits) : "";

            string bait = Favorite(all.Select(r => r.Bait));
            string rod = Favorite(all.Select(r => r.Rod));
            var gear = new List<string>();
            if (bait != null) gear.Add($"<color=#9fb3c8>{Loc.Get("BF_RECORDS_FAV_BAIT")}</color> {Bait.Find(bait).Name}");
            if (rod != null) gear.Add($"<color=#9fb3c8>{Loc.Get("BF_RECORDS_FAV_ROD")}</color> {RodType.Find(rod).Name}");
            _gear.text = string.Join(Dot, gear);
        }

        private const string Dot = "  ·  ";

        /// <summary>The most common non-empty id, or null.</summary>
        private static string Favorite(IEnumerable<string> ids) =>
            ids.Where(id => !string.IsNullOrEmpty(id)).GroupBy(id => id).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key;

        private static readonly Color EmptyCover = new Color(0.1f, 0.2f, 0.3f);
        private static readonly Color LoadingCover = new Color(0.18f, 0.33f, 0.45f);
        private static readonly Color CoverHover = new Color(0.6f, 0.85f, 1f);

        private void SetBest(int index, string label, CatchRecord record, Func<CatchRecord, string> value)
        {
            _best[index] = record;
            // The song name goes last: with wrapping off, an ellipsis ends the whole text where a line overflows
            _bestTexts[index].text = record == null
                ? $"<color=#9fb3c8>{label}</color>\n-"
                : $"<color=#9fb3c8>{label}</color>\n{value(record)}\n{MapInfoText.Escape(record.SongName)}";
            if (record != null)
            {
                var map = record.ToMapRef();
                _covers.Request(map.Hash, map.CoverUrl);
            }
            UpdateCover(index);
        }

        private void UpdateCover(int index)
        {
            var record = _best[index];
            var image = _bestImages[index];
            Sprite cover = null;
            if (record != null) _covers.TryGet(record.Hash ?? "", out cover);
            image.sprite = cover;
            var color = record == null ? EmptyCover : cover == null ? LoadingCover : Color.white;
            image.DefaultColor = color;
            image.HighlightColor = record == null ? color : CoverHover;
        }

        private void OnCoverLoaded(string hash)
        {
            if (_labels == null) return;
            for (int i = 0; i < _best.Length; i++)
                if (_best[i] != null && _best[i].Hash == hash) UpdateCover(i);
        }

        private void ShowBest(int index)
        {
            if (_best[index] != null) BestSelected?.Invoke(_best[index]);
        }

        [UIAction("best-0")] private void OnBest0() => ShowBest(0);
        [UIAction("best-1")] private void OnBest1() => ShowBest(1);
        [UIAction("best-2")] private void OnBest2() => ShowBest(2);

        private RectTransform _xpFill;

        /// <summary>
        /// The XP bar: two flat no-glow images inside the track element, kept out of its layout group.
        /// (BSML's rounded panel background is too faint and doesn't slice well at this height.)
        /// </summary>
        private void SetXpBar(float progress)
        {
            if (_xpFill == null)
            {
                CreateBarPart("Track", XpTrackColor);
                _xpFill = CreateBarPart("Fill", XpFillColor);
            }
            _xpFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
        }

        private RectTransform CreateBarPart(string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(_xpTrack, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            var image = go.AddComponent<HMUI.ImageView>();   // ImageView follows the curved canvas; a plain Image stays flat
            image.sprite = Utilities.ImageResources.WhitePixel;
            image.material = Utilities.ImageResources.NoGlowMat;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }
    }
}
