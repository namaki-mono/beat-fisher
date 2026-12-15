using BeatFisher.BeatSaver;
using BeatFisher.Core;
using BeatFisher.Data;
using BeatFisher.Maps;
using BeatSaberMarkupLanguage;
using HMUI;

namespace BeatFisher.UI
{
    /// <summary>
    /// The "BeatFisher" screen opened from the main menu's mod buttons:
    /// settings on the left, the catch journal in the middle, angler records on the right.
    /// Selecting a fish in the journal swaps the records for that fish's details, like the game's level detail.
    /// The journal's Customize button swaps the middle panel for the Customize one (and its Journal button back).
    /// </summary>
    internal class BeatFisherFlowCoordinator : FlowCoordinator
    {
        public SettingsViewController Settings { get; private set; }
        public JournalViewController Journal { get; private set; }
        public RecordsViewController Records { get; private set; }
        public FishDetailViewController Detail { get; private set; }
        public CustomizeViewController Customize { get; private set; }

        private bool _detailShown;

        private void Awake()
        {
            if (Settings == null) Settings = BeatSaberUI.CreateViewController<SettingsViewController>();
            if (Journal == null) Journal = BeatSaberUI.CreateViewController<JournalViewController>();
            if (Records == null) Records = BeatSaberUI.CreateViewController<RecordsViewController>();
            if (Detail == null) Detail = BeatSaberUI.CreateViewController<FishDetailViewController>();
            if (Customize == null) Customize = BeatSaberUI.CreateViewController<CustomizeViewController>();
        }

        public void Setup(CatchHistory history, Angler angler, JournalCovers covers, MapDownloader downloader, CaughtPlaylist playlist,
            LevelNavigator navigator, BeatSaverClient client, ModeRules mode, Unlocks unlocks, Loadout loadout, CosmeticPrefs cosmetics, DevCheats cheats, CosmeticDresser dresser)
        {
            Settings.Setup(mode, loadout, cheats);
            Journal.Setup(history, covers);
            Records.Setup(history, angler, mode, unlocks, covers);
            Detail.Setup(client, history, covers, downloader, playlist, navigator, unlocks, cosmetics);
            Customize.Setup(unlocks, cosmetics, dresser);
            Journal.CustomizeClicked -= ShowCustomize;
            Journal.CustomizeClicked += ShowCustomize;
            Customize.JournalClicked -= ShowJournal;
            Customize.JournalClicked += ShowJournal;
            Journal.EntrySelected -= OnEntrySelected;
            Journal.EntrySelected += OnEntrySelected;
            Records.BestSelected -= OnBestSelected;
            Records.BestSelected += OnBestSelected;
            Detail.Closed -= OnDetailClosed;
            Detail.Closed += OnDetailClosed;
        }

        /// <summary>A personal best clicked in the records: its details, with nothing left selected in the journal.</summary>
        private void OnBestSelected(CatchRecord record)
        {
            Journal.ClearSelection();
            OnEntrySelected(record);
        }

        /// <summary>Close on the details card: deselect in the journal, which brings the records back.</summary>
        private void OnDetailClosed()
        {
            Journal.ClearSelection();
            OnEntrySelected(null);
        }

        protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            if (firstActivation)
            {
                SetTitle("BeatFisher");
                showBackButton = true;
            }
            if (addedToHierarchy)
            {
                _detailShown = false;
                ProvideInitialViewControllers(Journal, Settings, Records);
            }
        }

        private void ShowCustomize()
        {
            if (!isActivated || topViewController == Customize) return;
            // A fish's details belong with the journal: the records come back
            Journal.ClearSelection();
            OnEntrySelected(null);
            ReplaceTopViewController(Customize, animationType: ViewController.AnimationType.None);
        }
        private void ShowJournal()
        {
            if (!isActivated || topViewController == Journal) return;
            ReplaceTopViewController(Journal, animationType: ViewController.AnimationType.None);
        }

        private void OnEntrySelected(CatchRecord record)
        {
            if (!isActivated) return;
            if (record != null)
            {
                Detail.Show(record);
                if (!_detailShown) SetRightScreenViewController(Detail, ViewController.AnimationType.None);
            }
            else if (_detailShown)
            {
                SetRightScreenViewController(Records, ViewController.AnimationType.None);
            }
            _detailShown = record != null;
        }

        protected override void BackButtonWasPressed(ViewController topViewController)
        {
            BeatSaberUI.MainFlowCoordinator.DismissFlowCoordinator(this);
        }

        private void OnDestroy()
        {
            if (Settings != null) Destroy(Settings.gameObject);
            if (Journal != null) Destroy(Journal.gameObject);
            if (Records != null) Destroy(Records.gameObject);
            if (Detail != null) Destroy(Detail.gameObject);
            if (Customize != null) Destroy(Customize.gameObject);
        }
    }
}
