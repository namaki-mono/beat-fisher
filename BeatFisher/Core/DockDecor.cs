using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BeatFisher.BeatSaver;
using BeatFisher.Data;
using BeatFisher.Fish;
using BeatFisher.Maps;
using BeatFisher.UI;
using BeatFisher.World;
using BeatSaberMarkupLanguage.FloatingScreen;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace BeatFisher.Core
{
    /// <summary>
    /// The decoration spots: the two ends of the dock and the water beside it, each showing the picked decoration
    /// (Empty by default). Also works out the catch the trophy plaque and aquarium show (the one picked on a fish's details
    /// card, else the heaviest landed catch of the current mode's journal) with its cover, on the dock and in the Customize
    /// preview, and makes those two clickable: the trophy panel opens above them.
    /// </summary>
    internal class DockDecor : IInitializable, ITickable, IDisposable
    {
        // Centered on the dock's far plank, either side of the pier sign, and floating off the dock's left side
        private static readonly Vector3 LeftSpot = new Vector3(-0.5f, 0.045f, 2.25f);
        private static readonly Vector3 RightSpot = new Vector3(0.5f, 0.045f, 2.25f);
        private static readonly Vector3 WaterSpot = new Vector3(-1.25f, Lake.SurfaceY, 1.9f);
        /// <summary>Every decoration's size on the dock (and on the turntable).</summary>
        public const float Size = 1.1f;
        private const float CanvasScale = 0.01f;

        private readonly FishingWorld _world;
        private readonly ModeRules _mode;
        private readonly CosmeticPrefs _cosmetics;
        private readonly CatchHistory _history;
        private readonly BeatSaverClient _client;
        private readonly OwnedMaps _owned;
        private readonly TrophyPanel _panel;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly Transform[] _spots = new Transform[3];
        private readonly Transform[] _shown = new Transform[3];
        private readonly string[] _shownIds = new string[3];
        private readonly FloatingScreen[] _hits = new FloatingScreen[3];

        // What the plaque and aquarium show, and the covers loaded for them (by map hash)
        private CatchRecord _plaqueCatch;
        private CatchRecord _aquariumCatch;
        private readonly Dictionary<string, Texture2D> _covers = new Dictionary<string, Texture2D>();
        private readonly HashSet<string> _loading = new HashSet<string>();

        /// <summary>Raised when what the plaque or aquarium shows changes (or its cover finishes loading).</summary>
        public event Action CatchChanged;

        public DockDecor(FishingWorld world, ModeRules mode, CosmeticPrefs cosmetics, CatchHistory history, BeatSaverClient client, OwnedMaps owned, TrophyPanel panel)
        {
            _world = world;
            _mode = mode;
            _cosmetics = cosmetics;
            _history = history;
            _client = client;
            _owned = owned;
            _panel = panel;
        }

        public void Initialize()
        {
            var positions = new[] { LeftSpot, RightSpot, WaterSpot };
            for (int i = 0; i < _spots.Length; i++)
            {
                var spot = new GameObject($"DecorSpot_{(DecorSpot)i}").transform;
                spot.SetParent(_world.Root, false);
                spot.localPosition = positions[i];
                // Front (-Z) faces the player, who stands at the origin
                spot.localEulerAngles = new Vector3(0f, Mathf.Atan2(positions[i].x, positions[i].z) * Mathf.Rad2Deg, 0f);
                spot.localScale = Vector3.one * Size;
                _spots[i] = spot;
            }
            _history.Changed += RefreshCatch;
            _mode.ModeChanged += RefreshCatch;
            // A fish picked for the plaque or aquarium
            _cosmetics.CosmeticsChanged += RefreshCatch;
            RefreshCatch();
        }

        public void Dispose()
        {
            _history.Changed -= RefreshCatch;
            _mode.ModeChanged -= RefreshCatch;
            _cosmetics.CosmeticsChanged -= RefreshCatch;
            _cts.Cancel();
            foreach (var hit in _hits)
                if (hit != null) UnityEngine.Object.Destroy(hit.gameObject);
            foreach (var cover in _covers.Values)
                if (cover != null) UnityEngine.Object.Destroy(cover);
        }

        public void Tick()
        {
            if (!_world.IsBuilt) return;
            // The Mini pond has no dock, so no decorations
            bool shown = Lake.Shape.HasDock;
            for (int i = 0; i < _spots.Length; i++)
            {
                if (_spots[i].gameObject.activeSelf != shown) _spots[i].gameObject.SetActive(shown);
                if (_hits[i] != null && _hits[i].gameObject.activeSelf != shown) _hits[i].gameObject.SetActive(shown);
            }
            // A new pick (or an unlock, or a mode change): swap that spot's decoration
            for (int i = 0; i < _spots.Length; i++)
            {
                var decor = _cosmetics.CurrentDecor((DecorSpot)i);
                if (decor.Id == _shownIds[i]) continue;
                if (_shown[i] != null) UnityEngine.Object.Destroy(_shown[i].gameObject);
                if (_hits[i] != null) UnityEngine.Object.Destroy(_hits[i].gameObject);
                _hits[i] = null;
                _shownIds[i] = decor.Id;
                _shown[i] = DecorModels.Build(decor.Id, _spots[i]);
                Dress(_shown[i]);
                var display = _shown[i]?.GetComponentInChildren<ICatchDisplay>();
                if (display != null) _hits[i] = HitArea(display);
            }
        }

        /// <summary>Hands a plaque or aquarium the catch it shows; other decorations are left alone.</summary>
        public void Dress(Transform decoration)
        {
            if (decoration == null) return;
            foreach (var display in decoration.GetComponentsInChildren<ICatchDisplay>())
            {
                var record = CatchFor(display);
                Texture2D cover = null;
                if (record?.Hash != null) _covers.TryGetValue(record.Hash, out cover);
                display.SetCatch(cover, record?.SongName, record?.WeightKg ?? 0f, record?.TraitKind ?? FishTrait.None);
            }
        }

        private CatchRecord CatchFor(ICatchDisplay display) => display is PlaqueDecor ? _plaqueCatch : _aquariumCatch;

        /// <summary>An invisible click target over a plaque or aquarium (like the tackle box lid's) that opens the trophy panel above it.</summary>
        private FloatingScreen HitArea(ICatchDisplay display)
        {
            var anchor = display.HitAnchor;
            Vector2 size = display.HitSize * anchor.lossyScale.x / CanvasScale;
            var screen = FloatingScreen.CreateFloatingScreen(size, false, anchor.position, anchor.rotation);
            screen.name = "BeatFisher_DecorClick";
            screen.transform.localScale = Vector3.one * CanvasScale;
            var hit = new GameObject("ClickArea", typeof(RectTransform));
            var rect = (RectTransform)hit.transform;
            rect.SetParent(screen.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            hit.AddComponent<Image>().color = Color.clear;   // invisible, but still a raycast target
            hit.AddComponent<Button>().onClick.AddListener(() =>
            {
                var record = CatchFor(display);
                if (record == null) return;
                _covers.TryGetValue(record.Hash ?? "", out var cover);
                _panel.Toggle(record, cover, anchor.position);
            });
            return screen;
        }

        private void RefreshCatch()
        {
            var landed = _history.Records.Where(r => r.Landed).ToList();
            var heaviest = landed.OrderByDescending(r => r.WeightKg).FirstOrDefault();
            var plaque = Pick(landed, Decoration.Plaque) ?? heaviest;
            var aquarium = Pick(landed, Decoration.Aquarium) ?? heaviest;
            if (plaque == _plaqueCatch && aquarium == _aquariumCatch) return;
            _plaqueCatch = plaque;
            _aquariumCatch = aquarium;

            // Keep only the covers still shown, and fetch any missing
            var wanted = new HashSet<string>(new[] { plaque?.Hash, aquarium?.Hash }.Where(h => h != null));
            foreach (var hash in _covers.Keys.Where(h => !wanted.Contains(h)).ToList())
            {
                if (_covers[hash] != null) UnityEngine.Object.Destroy(_covers[hash]);
                _covers.Remove(hash);
            }
            foreach (var record in new[] { plaque, aquarium })
                if (record?.Hash != null && !_covers.ContainsKey(record.Hash) && !_loading.Contains(record.Hash))
                    LoadCover(record.Hash, record.ToMapRef().CoverUrl);
            DressAll();
        }

        /// <summary>The picked map's heaviest catch in this journal, or null (none picked, or not in this mode's journal).</summary>
        private CatchRecord Pick(List<CatchRecord> landed, string decorationId)
        {
            string hash = _cosmetics.DisplayedCatch(decorationId);
            return hash == null ? null : landed.Where(r => r.Hash == hash).OrderByDescending(r => r.WeightKg).FirstOrDefault();
        }

        private async void LoadCover(string hash, string url)
        {
            _loading.Add(hash);
            try
            {
                var cover = await _owned.LoadCover(hash, _cts.Token) ?? await _client.DownloadTexture(url, _cts.Token);
                // Another fish may have taken its place while this was downloading
                if (_cts.IsCancellationRequested || (_plaqueCatch?.Hash != hash && _aquariumCatch?.Hash != hash))
                {
                    if (cover != null) UnityEngine.Object.Destroy(cover);
                    return;
                }
                _covers[hash] = cover;
                DressAll();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Plugin.Log.Warn($"Couldn't load a cover for the dock: {ex.Message}");
            }
            finally
            {
                _loading.Remove(hash);
            }
        }

        private void DressAll()
        {
            foreach (var shown in _shown) Dress(shown);
            CatchChanged?.Invoke();
        }
    }
}
