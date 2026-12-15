using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BeatFisher.Content;
using BeatFisher.BeatSaver;
using BeatFisher.Core;
using BeatFisher.Data;
using BeatFisher.Maps;
using BeatSaberMarkupLanguage;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.FloatingScreen;
using HMUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace BeatFisher.UI
{
    /// <summary>
    /// The catch panel's twin for a fish on the trophy plaque or in the aquarium (2.7g): clicking either opens it floating
    /// above the decoration with the fish's cover, map details and stats, and Close / Keep / Play. Map details fill in
    /// from BeatSaver; Keep and Play download it like the journal's details card. Grabbing the rod puts it away.
    /// </summary>
    internal class TrophyPanel : IInitializable, IDisposable
    {
        private const string ResourceName = "BeatFisher.UI.TrophyPanel.bsml";
        private static readonly Vector2 Size = new Vector2(84f, 56f);
        // A little larger than the catch panel: it floats over the dock's far end, about twice as far away
        private const float Scale = 0.014f;
        private const float Above = 0.3f;

        private readonly BeatSaverClient _client;
        private readonly CatchHistory _history;
        private readonly MapDownloader _downloader;
        private readonly CaughtPlaylist _playlist;
        private readonly LevelNavigator _navigator;
        private readonly FishingSession _session;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly Dictionary<string, MapDetail> _maps = new Dictionary<string, MapDetail>();

        private FloatingScreen _screen;
        private Sprite _coverSprite;
        private CatchRecord _record;
        private Vector3 _anchor;
        private bool _busy;

#pragma warning disable CS0649 // assigned by BSML
        [UIComponent("cover")] private ImageView _cover;
        [UIComponent("title")] private TextMeshProUGUI _title;
        [UIComponent("details")] private TextMeshProUGUI _details;
        [UIComponent("catch")] private TextMeshProUGUI _catch;
        [UIComponent("status")] private TextMeshProUGUI _status;
        [UIComponent("keep-button")] private Button _keepButton;
        [UIComponent("play-button")] private Button _playButton;
#pragma warning restore CS0649

        public TrophyPanel(BeatSaverClient client, CatchHistory history, MapDownloader downloader, CaughtPlaylist playlist,
            LevelNavigator navigator, FishingSession session)
        {
            _client = client;
            _history = history;
            _downloader = downloader;
            _playlist = playlist;
            _navigator = navigator;
            _session = session;
        }

        public void Initialize() => _session.StateChanged += OnStateChanged;

        public void Dispose()
        {
            _session.StateChanged -= OnStateChanged;
            _cts.Cancel();
            if (_screen != null) UnityEngine.Object.Destroy(_screen.gameObject);
            if (_coverSprite != null) UnityEngine.Object.Destroy(_coverSprite);
        }

        private bool Visible => _screen != null && _screen.gameObject.activeSelf;

        // The rod in hand: fishing, so the panel goes
        private void OnStateChanged(FishingState state)
        {
            if (_session.RodHand != null) Hide();
        }

        /// <summary>
        /// Opens the panel for <paramref name="record"/> above <paramref name="anchor"/> (a decoration's world position),
        /// or, clicked again on the same decoration, closes it.
        /// </summary>
        public void Toggle(CatchRecord record, Texture2D cover, Vector3 anchor)
        {
            if (Visible && record == _record && anchor == _anchor)
            {
                Hide();
                return;
            }
            EnsureCreated();
            _record = record;
            _anchor = anchor;
            Vector3 position = anchor + Vector3.up * (Above + Size.y * Scale / 2f);
            var cam = Camera.main;
            Vector3 away = cam == null ? Vector3.forward : position - cam.transform.position;
            away.y = 0f;
            _screen.transform.SetPositionAndRotation(position, Quaternion.LookRotation(away.sqrMagnitude > 0.0001f ? away : Vector3.forward));

            if (_coverSprite != null) UnityEngine.Object.Destroy(_coverSprite);
            _coverSprite = cover != null ? Sprite.Create(cover, new Rect(0, 0, cover.width, cover.height), new Vector2(0.5f, 0.5f), 100f) : null;
            _cover.sprite = _coverSprite;
            _catch.text = FishDetailViewController.CatchLine(record);
            _status.text = "";
            FillDetails();
            SetBusy(_busy);
            _screen.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (_screen != null) _screen.gameObject.SetActive(false);
        }

        private void EnsureCreated()
        {
            if (_screen != null) return;
            _screen = FloatingScreen.CreateFloatingScreen(Size, false, Vector3.zero, Quaternion.identity);
            _screen.name = "BeatFisher_TrophyPanel";
            BSMLParser.Instance.Parse(Utilities.GetResourceContent(typeof(TrophyPanel).Assembly, ResourceName), _screen.gameObject, this);
            _screen.transform.localScale = Vector3.one * Scale;
        }

        /// <summary>What the history saved at once; the full details once BeatSaver answers (cached per map).</summary>
        private void FillDetails()
        {
            var record = _record;
            if (record.Key != null && _maps.TryGetValue(record.Key, out var map))
            {
                var version = map.Versions?.FirstOrDefault(v => string.Equals(v.Hash, record.Hash, StringComparison.OrdinalIgnoreCase)) ?? map.PublishedVersion;
                _title.text = MapInfoText.Title(record.SongName, map.Metadata?.SongSubName);
                _details.text = MapInfoText.Details(map, version, record.Mapper);
                return;
            }
            _title.text = MapInfoText.Title(record.SongName, null);
            _details.text = $"<line-height=118%>{MapInfoText.Artist(record.SongAuthor, record.Mapper)}";
            if (record.Key != null) LoadMap(record);
        }

        private async void LoadMap(CatchRecord record)
        {
            try
            {
                var map = await _client.MapById(record.Key, _cts.Token);
                if (map == null) return;
                _maps[record.Key] = map;
                if (_record == record) FillDetails();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Plugin.Log.Warn($"Couldn't load map {record.Key} for the trophy panel: {ex.Message}");
            }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _keepButton.interactable = !busy;
            _playButton.interactable = !busy;
        }

        [UIAction("close")] private void OnClose() => Hide();
        [UIAction("keep")] private void OnKeep() => Take(false);
        [UIAction("play")] private void OnPlay() => Take(true);

        /// <summary>Keep / Play: download it (if needed), add it to Caught Fish, and for Play open it in Solo, like the details card.</summary>
        private async void Take(bool play)
        {
            var record = _record;
            if (record == null || _busy) return;
            SetBusy(true);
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
                {
                    Hide();
                    _navigator.OpenInSolo(level);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Plugin.Log.Error($"Trophy panel download failed for {record.SongName}: {ex}");
                _status.text = $"<color=#ff8080>{Loc.Get("BF_UI_DOWNLOAD_FAILED")}</color>";
            }
            finally
            {
                SetBusy(false);
            }
        }
    }
}
