using System;
using BeatFisher.Content;
using BeatFisher.BeatSaver;
using BeatFisher.Core;
using BeatFisher.Data;
using BeatFisher.Maps;
using BeatSaberMarkupLanguage;
using BeatSaberMarkupLanguage.MenuButtons;
using Zenject;

namespace BeatFisher.UI
{
    /// <summary>
    /// The main-menu mod button: "BeatFisher" (journal, records, settings).
    /// Registered for this menu and removed after it.
    /// </summary>
    internal class MenuIntegration : IInitializable, IDisposable
    {
        private readonly MapPrefetcher _pond;
        private readonly CatchHistory _history;
        private readonly Angler _angler;
        private readonly MapDownloader _downloader;
        private readonly CaughtPlaylist _playlist;
        private readonly LevelNavigator _navigator;
        private readonly JournalCovers _covers;
        private readonly BeatSaverClient _client;
        private readonly ModeRules _mode;
        private readonly Unlocks _unlocks;
        private readonly Loadout _loadout;
        private readonly CosmeticPrefs _cosmetics;
        private readonly DevCheats _cheats;
        private readonly AnglerFeedback _feedback;
        private readonly CosmeticDresser _dresser;
        private readonly FishingWorld _world;
        private MenuButton _settingsButton;
        private BeatFisherFlowCoordinator _flow;

        public MenuIntegration(MapPrefetcher pond, CatchHistory history,
            MapDownloader downloader, CaughtPlaylist playlist, LevelNavigator navigator, BeatSaverClient client, Angler angler, ModeRules mode, Unlocks unlocks, Loadout loadout, CosmeticPrefs cosmetics, DevCheats cheats, AnglerFeedback feedback,
            CosmeticDresser dresser, FishingWorld world, OwnedMaps owned)
        {
            _world = world;
            _mode = mode;
            _unlocks = unlocks;
            _loadout = loadout;
            _cosmetics = cosmetics;
            _cheats = cheats;
            _feedback = feedback;
            _dresser = dresser;
            _pond = pond;
            _history = history;
            _angler = angler;
            _downloader = downloader;
            _playlist = playlist;
            _navigator = navigator;
            _client = client;
            _covers = new JournalCovers(client, owned);
        }

        public void Initialize()
        {
            _settingsButton = new MenuButton("BeatFisher", Loc.Get("BF_UI_MENU_HINT"), OpenSettings);
            MenuButtons.Instance.RegisterButton(_settingsButton);
        }

        public void Dispose()
        {
            if (_flow != null)
            {
                _flow.Settings.EnabledChanged -= OnEnabledChanged;
                _flow.Settings.PondFiltersChanged -= _pond.InvalidateCandidates;
                _flow.Settings.TestLevelUpClicked -= _feedback.ShowTestBanner;
                _flow.Settings.ShaderTestClicked -= ToggleShaderTest;
                UnityEngine.Object.Destroy(_flow.gameObject);
            }
            if (_settingsButton != null) MenuButtons.Instance?.UnregisterButton(_settingsButton);
            _covers.Dispose();
        }

        private void OpenSettings()
        {
            CreateFlow();
            BeatSaberUI.MainFlowCoordinator.YoungestChildFlowCoordinatorOrSelf().PresentFlowCoordinator(_flow);
        }

        private void CreateFlow()
        {
            if (_flow == null)
            {
                _flow = BeatSaberUI.CreateFlowCoordinator<BeatFisherFlowCoordinator>();
                _flow.Setup(_history, _angler, _covers, _downloader, _playlist, _navigator, _client, _mode, _unlocks, _loadout, _cosmetics, _cheats, _dresser);
                _flow.Settings.EnabledChanged += OnEnabledChanged;
                _flow.Settings.PondFiltersChanged += _pond.InvalidateCandidates;
                _flow.Settings.TestLevelUpClicked += _feedback.ShowTestBanner;
                _flow.Settings.ShaderTestClicked += ToggleShaderTest;
            }
        }

        private void ToggleShaderTest()
        {
            if (_world.Root != null) World.ShaderTest.Toggle(_world.Root);
        }

        private void OnEnabledChanged(bool enabled)
        {
            if (enabled) _pond.InvalidateCandidates();   // restock now that fetching is allowed again
            Plugin.Log.Info($"BeatFisher {(enabled ? "enabled" : "disabled")}.");
            // The session and pond read the config each frame / refill, so the world follows on its own
        }
    }
}
