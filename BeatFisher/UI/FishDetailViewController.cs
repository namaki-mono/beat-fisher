using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using BeatFisher.Content;
using BeatFisher.BeatSaver;
using BeatFisher.Data;
using BeatFisher.Fish;
using BeatFisher.Core;
using BeatFisher.Maps;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using BeatSaberMarkupLanguage.ViewControllers;
using HMUI;
using TMPro;
using UnityEngine.UI;

namespace BeatFisher.UI
{
    /// <summary>
    /// The fish selected in the journal, shown where Angler Records usually sit (like the game's level detail beside
    /// the song list): cover, map details in the catch panel's style, the catch itself, and Keep / Play.
    /// What the history saved shows at once; BPM, votes and difficulties come from BeatSaver, cached per map.
    /// </summary>
    [ViewDefinition("BeatFisher.UI.FishDetailView.bsml")]
    internal class FishDetailViewController : BSMLAutomaticViewController
    {
        private BeatSaverClient _client;
        private CatchHistory _history;
        private JournalCovers _covers;
        private MapDownloader _downloader;
        private CaughtPlaylist _playlist;
        private LevelNavigator _navigator;
        private Unlocks _unlocks;
        private CosmeticPrefs _cosmetics;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        private readonly Dictionary<string, MapDetail> _maps = new Dictionary<string, MapDetail>();
        private readonly HashSet<string> _failed = new HashSet<string>();
        private readonly HashSet<string> _loading = new HashSet<string>();
        private CatchRecord _record;
        private bool _busy;

#pragma warning disable CS0649 // assigned by BSML
        [UIComponent("cover")] private ImageView _cover;
        [UIComponent("title")] private TextMeshProUGUI _title;
        [UIComponent("details")] private TextMeshProUGUI _details;
        [UIComponent("catch")] private TextMeshProUGUI _catch;
        [UIComponent("catch-meta")] private TextMeshProUGUI _catchMeta;
        [UIComponent("status")] private TextMeshProUGUI _status;
        [UIComponent("keep-button")] private Button _keepButton;
        [UIComponent("play-button")] private Button _playButton;
        [UIComponent("plaque-button")] private ClickableImage _plaqueButton;
        [UIComponent("aquarium-button")] private ClickableImage _aquariumButton;
#pragma warning restore CS0649

        /// <summary>The player closed the card (back to Angler Records).</summary>
        public event Action Closed;

        public void Setup(BeatSaverClient client, CatchHistory history, JournalCovers covers, MapDownloader downloader, CaughtPlaylist playlist, LevelNavigator navigator,
            Unlocks unlocks, CosmeticPrefs cosmetics)
        {
            _client = client;
            _history = history;
            _covers = covers;
            _downloader = downloader;
            _playlist = playlist;
            _navigator = navigator;
            _unlocks = unlocks;
            _cosmetics = cosmetics;
        }

        /// <summary>Shows a journal entry (safe to call before the view has been parsed).</summary>
        public void Show(CatchRecord record)
        {
            if (record != _record) _status?.SetText("");
            _record = record;
            Fill();
        }

        protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            base.DidActivate(firstActivation, addedToHierarchy, screenSystemEnabling);
            if (_covers == null) return;
            _covers.Loaded += OnCoverLoaded;
            _cosmetics.CosmeticsChanged += UpdateDisplayButtons;
            Fill();
        }

        protected override void DidDeactivate(bool removedFromHierarchy, bool screenSystemDisabling)
        {
            base.DidDeactivate(removedFromHierarchy, screenSystemDisabling);
            if (_covers != null) _covers.Loaded -= OnCoverLoaded;
            if (_cosmetics != null) _cosmetics.CosmeticsChanged -= UpdateDisplayButtons;
        }

        protected override void OnDestroy()
        {
            _cts.Cancel();
            base.OnDestroy();
        }

        private void Fill()
        {
            var record = _record;
            if (record == null || _title == null) return;

            _cover.sprite = _covers.TryGet(record.Hash ?? "", out var sprite) ? sprite : null;
            var mapRef = record.ToMapRef();
            _covers.Request(mapRef.Hash, mapRef.CoverUrl);

            _catch.text = CatchLine(record);
            _catchMeta.text = MetaLine(record);
            UpdateActions();
            UpdateDisplayButtons();

            if (record.Key != null && _maps.TryGetValue(record.Key, out var map))
            {
                var version = map.Versions?.FirstOrDefault(v => string.Equals(v.Hash, record.Hash, StringComparison.OrdinalIgnoreCase)) ?? map.PublishedVersion;
                _title.text = MapInfoText.Title(record.SongName, map.Metadata?.SongSubName);
                _details.text = MapInfoText.Details(map, version, record.Mapper);
                return;
            }

            // Until BeatSaver answers: what the history saved
            _title.text = MapInfoText.Title(record.SongName, null);
            bool failed = record.Key == null || _failed.Contains(record.Key);
            _details.text = $"<line-height=118%>{MapInfoText.Artist(record.SongAuthor, record.Mapper)}\n" +
                $"<color=#9fb3c8>{Loc.Get(failed ? "BF_MAPINFO_UNAVAILABLE" : "BF_MAPINFO_LOADING")}</color>";
            if (!failed) LoadMap(record.Key);
        }

        private async void LoadMap(string key)
        {
            if (!_loading.Add(key)) return;
            try
            {
                var map = await _client.MapById(key, _cts.Token);
                if (map != null) _maps[key] = map;
                else _failed.Add(key);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                Plugin.Log.Warn($"Couldn't load map {key} for the journal: {ex.Message}");
                _failed.Add(key);
            }
            finally
            {
                _loading.Remove(key);
            }
            if (_record?.Key == key) Fill();
        }

        private void OnCoverLoaded(string hash)
        {
            if (_record != null && _record.Hash == hash && _cover != null && _covers.TryGet(hash, out var sprite))
                _cover.sprite = sprite;
        }

        /// <summary>The fish itself: weight, trait and species (also the trophy panel's stats line).</summary>
        internal static string CatchLine(CatchRecord r)
        {
            var parts = new List<string> { FishSize.Label(r.WeightKg) };
            if (r.TraitKind != FishTrait.None) parts.Add(FishTraits.Colored(r.TraitKind));
            parts.Add(r.Species != null ? $"<color=#ffd9f0>{r.Species.Name}</color>" : $"<color=#9fb3c8>{Loc.Get("BF_UI_UNIDENTIFIED")}</color>");
            return string.Join(MapInfoText.Dot, parts);
        }

        /// <summary>How it was caught: the bait and rod picked, and when.</summary>
        private static string MetaLine(CatchRecord r)
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(r.Bait)) parts.Add(r.BaitLabel);
            if (!string.IsNullOrEmpty(r.Rod)) parts.Add(RodType.Find(r.Rod).Name);
            parts.Add(Loc.Date(r.Time.ToLocalTime(), "BF_FMT_DATE_SHORT"));
            return string.Join(MapInfoText.Dot, parts);
        }

        private static readonly UnityEngine.Color DisplayIdle = new UnityEngine.Color(0.85f, 0.9f, 0.95f);
        private static readonly UnityEngine.Color DisplayOn = new UnityEngine.Color(1f, 0.78f, 0.25f);

        [UIAction("toggle-plaque")] private void TogglePlaque() => ToggleDisplay(Decoration.Plaque);
        [UIAction("toggle-aquarium")] private void ToggleAquarium() => ToggleDisplay(Decoration.Aquarium);

        /// <summary>Puts this fish on the plaque or in the aquarium, or (already there) back to the heaviest catch.</summary>
        private void ToggleDisplay(string decorationId)
        {
            if (_record?.Hash == null) return;
            bool shown = _cosmetics.DisplayedCatch(decorationId) == _record.Hash;
            _cosmetics.SetDisplayedCatch(decorationId, shown ? null : _record.Hash);   // raises CosmeticsChanged: the buttons and the dock follow
        }

        /// <summary>The plaque and aquarium buttons: for landed fish, once each decoration is unlocked; gold while this fish is on display.</summary>
        private void UpdateDisplayButtons()
        {
            if (_plaqueButton == null || _cosmetics == null) return;
            UpdateDisplayButton(_plaqueButton, Decoration.Plaque, "BF_HINT_PLAQUE_SHOW", "BF_HINT_PLAQUE_SHOWING");
            UpdateDisplayButton(_aquariumButton, Decoration.Aquarium, "BF_HINT_AQUARIUM_SHOW", "BF_HINT_AQUARIUM_SHOWING");
        }

        private void UpdateDisplayButton(ClickableImage button, string decorationId, string showKey, string showingKey)
        {
            bool available = _record != null && _record.Landed && _record.Hash != null && _unlocks.IsUnlocked(Decoration.Find(decorationId));
            button.gameObject.SetActive(available);
            if (!available) return;
            bool shown = _cosmetics.DisplayedCatch(decorationId) == _record.Hash;
            var color = shown ? DisplayOn : DisplayIdle;
            button.DefaultColor = color;
            button.HighlightColor = UnityEngine.Color.Lerp(color, UnityEngine.Color.white, 0.5f);
            var hint = button.GetComponent<HoverHint>();
            if (hint != null)
                hint.text = Loc.Get(shown ? showingKey : showKey);
        }

        private void UpdateActions()
        {
            if (_keepButton == null) return;
            bool has = _record != null && !_busy;
            bool owned = has && SongCore.Loader.GetLevelByHash(_record.Hash) != null;
            _keepButton.interactable = has && !owned;
            _playButton.interactable = has;
            _keepButton.GetComponentInChildren<TextMeshProUGUI>().text = Loc.Get(owned ? "BF_UI_IN_YOUR_SONGS" : "BF_UI_KEEP");
        }

        [UIAction("keep")] private void OnKeep() => Take(play: false);
        [UIAction("play")] private void OnPlay() => Take(play: true);
        [UIAction("close")] private void OnClose() => Closed?.Invoke();

        private async void Take(bool play)
        {
            var record = _record;
            if (record == null || _busy) return;
            _busy = true;
            UpdateActions();
            try
            {
                var map = record.ToMapRef();
                bool wasOwned = SongCore.Loader.GetLevelByHash(map.Hash) != null;
                var level = await _downloader.DownloadAndLoad(map,
                    p => _status.text = MapInfoText.DownloadProgress(p), _cts.Token);

                if (!wasOwned)
                {
                    _playlist.Add(map);
                    _history.MarkGrabbed(record);
                }
                _status.text = wasOwned ? "" : $"<color=#8be08a>{Loc.Get("BF_UI_ADDED")}</color>";
                if (play)
                    _navigator.OpenInSolo(level);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Plugin.Log.Error($"Journal download failed for {record.SongName}: {ex}");
                _status.text = $"<color=#ff8080>{Loc.Get("BF_UI_DOWNLOAD_FAILED")}</color>";
            }
            finally
            {
                _busy = false;
                if (_record == record) _catch.text = CatchLine(record);
                UpdateActions();
            }
        }
    }
}
