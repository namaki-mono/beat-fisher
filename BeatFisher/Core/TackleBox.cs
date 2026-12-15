using System;
using System.Linq;
using BeatFisher.Content;
using BeatFisher.BeatSaver;
using BeatFisher.Configuration;
using BeatFisher.Data;
using BeatFisher.Feedback;
using BeatFisher.Fish;
using BeatFisher.UI;
using BeatFisher.World;
using BeatSaberMarkupLanguage;
using BeatSaberMarkupLanguage.FloatingScreen;
using UnityEngine;
using Zenject;

namespace BeatFisher.Core
{
    /// <summary>
    /// The tackle box: a model on the dock plus a small floating bait picker above it. The picker browses every bait;
    /// an unlocked one is put on the hook at once (restocking the pond with fish that like it), a locked one just shows
    /// when it unlocks. Clicking the box closes the lid and shrinks the picker to just the bait in use; clicking again
    /// opens it.
    /// </summary>
    internal class TackleBox : IInitializable, ITickable, IDisposable
    {
        // Above the box, angled up toward a standing player: just over the open lid, or snug on the closed box
        private static readonly Vector3 OpenPanelOffset = new Vector3(0f, 0.54f, 0.04f);
        private static readonly Vector3 ClosedPanelOffset = new Vector3(0f, 0.34f, 0.02f);
        private const float PanelMoveSpeed = 8f;
        private const float PanelScale = 0.01f;
        // The drop-down list stands in for the description, 18 units taller: lower the panel by half so the name stays put
        private const float ListDrop = 0.09f;
        // Invisible click target just in front of the box, covering it and the open lid
        private static readonly Vector2 HitSize = new Vector2(42f, 44f);
        private static readonly Vector3 HitOffset = new Vector3(0f, 0.2f, -0.13f);
        // With the drop-down list open, just the box body: the lowered list hangs over the lid, and the hit area in front
        // of it would take the clicks meant for its bottom rows
        private static readonly Vector2 ListHitSize = new Vector2(42f, 18f);
        private static readonly Vector3 ListHitOffset = new Vector3(0f, 0.09f, -0.13f);
        private bool _hitForList;

        private readonly PluginConfig _config;
        private readonly ModeRules _mode;
        private readonly Unlocks _unlocks;
        private readonly Loadout _loadout;
        private readonly CosmeticPrefs _cosmetics;
        private readonly Angler _angler;
        private readonly FishingWorld _world;
        private readonly MapPrefetcher _pond;
        private readonly Sfx _sfx;
        private TackleBoxModel _model;
        private string _modelSkin;
        private FloatingScreen _screen;
        private FloatingScreen _hitScreen;
        private TackleBoxViewController _view;
        /// <summary>The bait the picker shows: the one in use, or a locked one being looked at.</summary>
        private Bait _browsing;

        public TackleBox(PluginConfig config, ModeRules mode, Unlocks unlocks, Loadout loadout, CosmeticPrefs cosmetics, Angler angler, FishingWorld world, MapPrefetcher pond, Sfx sfx)
        {
            _config = config;
            _mode = mode;
            _unlocks = unlocks;
            _loadout = loadout;
            _cosmetics = cosmetics;
            _angler = angler;
            _world = world;
            _pond = pond;
            _sfx = sfx;
        }

        /// <summary>The bait on the hook.</summary>
        public Bait Current => _loadout.CurrentBait;

        public void Initialize()
        {
            BuildModel();
            _world.Bobber.SetBait(Current.Color);
            _browsing = Current;
            _mode.ModeChanged += OnUnlocksChanged;
            _angler.XpGained += OnXpGained;
            var box = _model.transform;

            Vector3 pos = PanelPosition;
            Vector3 facing = pos - new Vector3(0f, pos.y, 0f);   // the player stands at the origin
            // Tall enough for the drop-down list, so its rows sit inside the screen and take clicks
            _screen = FloatingScreen.CreateFloatingScreen(new Vector2(50f, 50f), false, pos, Quaternion.LookRotation(facing) * Quaternion.Euler(25f, 0f, 0f));
            _screen.name = "BeatFisher_TackleBox";
            _view = BeatSaberUI.CreateViewController<TackleBoxViewController>();
            _view.Cycle += OnCycle;
            _view.Picked += OnPicked;
            _view.GenreCycle += OnGenreCycle;
            _view.GenrePicked += OnGenrePicked;
            _view.Expanded = _config.TackleBoxOpen;
            _screen.SetRootViewController(_view, HMUI.ViewController.AnimationType.None);
            _screen.transform.localScale = Vector3.one * PanelScale;
            ShowBrowsing();

            _hitScreen = DockPanels.CreateHitScreen("BeatFisher_TackleBoxLid", HitSize, box.TransformPoint(HitOffset), box.rotation, PanelScale, ToggleLid);
            _loadout.ContentReloaded += OnContentReloaded;
        }

        /// <summary>The baits were rebuilt: show the new copy of the one on display, and restock in case its filters changed.</summary>
        private void OnContentReloaded()
        {
            _browsing = Bait.Find(_browsing.Id);
            if (_browsing.Retired) _browsing = Current;
            _world.Bobber.SetBait(Current.Color);
            ShowBrowsing();
            _pond.Restock();
        }

        private Vector3 PanelPosition => _model.transform.position + (_config.TackleBoxOpen ? OpenPanelOffset : ClosedPanelOffset);

        /// <summary>Builds the box in the skin in use (2.7g), keeping the lid as it was.</summary>
        private void BuildModel()
        {
            if (_model != null) UnityEngine.Object.Destroy(_model.gameObject);
            _modelSkin = _cosmetics.CurrentSkin(SkinKind.TackleBox).Id;
            _model = TackleBoxModel.Create(_world.Root, _config.TackleBoxOpen, _modelSkin);
        }

        public void Tick()
        {
            if (!_world.IsBuilt)
            {
                DockPanels.FollowWorld(_world.Root, _screen, _hitScreen);   // the root is inactive, so this hides them
                return;
            }
            // A new skin picked (or unlocked, or the mode changed): swap the box
            if (_model != null && _cosmetics.CurrentSkin(SkinKind.TackleBox).Id != _modelSkin) BuildModel();

            // On the dock, or on the floor by the Mini pond (which has no dock)
            if (_model != null)
            {
                var pos = TackleBoxModel.Position;
                if (!Lake.Shape.HasDock) pos.y = 0f;
                if (_model.transform.localPosition != pos)
                {
                    _model.transform.localPosition = pos;
                    if (_hitScreen != null)
                        _hitScreen.transform.position = _model.transform.TransformPoint(_hitForList ? ListHitOffset : HitOffset);
                }
            }

            // Glide the panel down onto the closed box, or back up above the open lid
            if (_screen != null)
            {
                var t = _screen.transform;
                Vector3 target = PanelPosition - (_view.ListOpen ? t.up * ListDrop : Vector3.zero);
                t.position = Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-PanelMoveSpeed * Time.deltaTime));
            }

            if (_hitScreen != null && _view.ListOpen != _hitForList)
            {
                _hitForList = _view.ListOpen;
                var box = _model.transform;
                ((RectTransform)_hitScreen.transform).sizeDelta = _hitForList ? ListHitSize : HitSize;
                _hitScreen.transform.position = box.TransformPoint(_hitForList ? ListHitOffset : HitOffset);
            }

            DockPanels.FollowWorld(_world.Root, _screen, _hitScreen);
        }

        public void Dispose()
        {
            _mode.ModeChanged -= OnUnlocksChanged;
            _loadout.ContentReloaded -= OnContentReloaded;
            _angler.XpGained -= OnXpGained;
            if (_view != null)
            {
                _view.Cycle -= OnCycle;
                _view.Picked -= OnPicked;
                _view.GenreCycle -= OnGenreCycle;
                _view.GenrePicked -= OnGenrePicked;
                UnityEngine.Object.Destroy(_view.gameObject);
            }
            if (_screen != null) UnityEngine.Object.Destroy(_screen.gameObject);
            if (_hitScreen != null) UnityEngine.Object.Destroy(_hitScreen.gameObject);
        }

        private void ToggleLid()
        {
            bool open = !_config.TackleBoxOpen;
            _config.TackleBoxOpen = open;
            _model.SetOpen(open);
            _view.Expanded = open;
            // Closed, the box shows the bait in use (not a locked one left on display)
            if (!open)
            {
                _browsing = Current;
                ShowBrowsing();
            }
            _sfx.Play(SfxKind.Click, _model.transform.position, 0.8f, open ? 1.1f : 0.8f);
        }

        private void OnCycle(int step)
        {
            int count = Bait.All.Count;
            int index = Math.Max(0, IndexOf(_browsing));
            Browse(DockPanels.Cycle(index, step, count));
        }

        private void OnPicked(int index)
        {
            if (index >= 0 && index < Bait.All.Count) Browse(index);
        }

        /// <summary>Shows a bait, putting it on the hook if it can be used.</summary>
        private void Browse(int index)
        {
            _browsing = Bait.All[index];
            if (_loadout.CanUse(_browsing))
                Equip(_browsing);
            ShowBrowsing();
            _sfx.Play(SfxKind.Click, _model.transform.position, 0.8f, 1.3f);
        }

        private void OnGenreCycle(int step)
        {
            if (_browsing.Choice == null) return;
            int count = _browsing.Choice.Options.Count;
            int index = Math.Max(0, ChoiceIndex);
            PickChoice(DockPanels.Cycle(index, step, count));
        }

        private void OnGenrePicked(int index)
        {
            if (_browsing.Choice != null && index >= 0 && index < _browsing.Choice.Options.Count) PickChoice(index);
        }

        /// <summary>Sets the bait's choice (the Genre Lure's genre); with that bait on the hook the pond restocks for it.</summary>
        private void PickChoice(int index)
        {
            var option = _browsing.Choice.Options[index];
            if (_config.BaitGenre != option.value)
            {
                _config.BaitGenre = option.value;
                if (Current.Choice != null) _pond.Restock();
                Plugin.Log.Info($"{_browsing.Name}: {option.label}");
            }
            ShowBrowsing();
            _sfx.Play(SfxKind.Click, _model.transform.position, 0.8f, 1.3f);
        }

        private int ChoiceIndex
        {
            get
            {
                string value = _loadout.ChoiceValue(_browsing);
                var options = _browsing.Choice.Options;
                for (int i = 0; i < options.Count; i++)
                    if (options[i].value == value) return i;
                return -1;
            }
        }

        private static int IndexOf(Bait bait)
        {
            for (int i = 0; i < Bait.All.Count; i++)
                if (Bait.All[i] == bait) return i;
            return -1;
        }

        /// <summary>Puts an (unlocked) bait on the hook: the bobber shows it and the pond restocks for it.</summary>
        private void Equip(Bait bait)
        {
            var before = Current;
            _config.Bait = bait.Id;
            if (Current == before) return;
            _world.Bobber.SetBait(Current.Color);
            _pond.Restock();
            Plugin.Log.Info($"Bait: {Current.Name}");
        }

        private void OnXpGained(XpGain gain)
        {
            if (gain.LeveledUp) OnUnlocksChanged();
        }

        /// <summary>A level up or mode change: a locked bait on display may have just unlocked (or the other way round).</summary>
        private void OnUnlocksChanged()
        {
            if (_loadout.CanUse(_browsing))
                Equip(_browsing);
            _world.Bobber.SetBait(Current.Color);   // the pond itself restocks on a mode change
            ShowBrowsing();
        }

        private void ShowBrowsing()
        {
            // A locked bait says when it unlocks; an unlocked one whose maps need a missing mod says which
            string note = !_unlocks.IsUnlocked(_browsing) ? _unlocks.LockedNote(_browsing)
                : !_loadout.IsPlayable(_browsing) ? Loc.Get("BF_BAIT_NEEDS_MOD_INSTALLED", ("mod", _browsing.RequiredModName))
                : null;
            _view.Show(_browsing, note, _browsing.Choice?.Label(_loadout.ChoiceValue(_browsing)));
            var rows = Bait.All.Select(b => new PickerList.Row(b.Name, b.Color,
                !_unlocks.IsUnlocked(b) ? _unlocks.LockedLabel(b) : !_loadout.IsPlayable(b) ? Loc.Get("BF_BAIT_NEEDS_MOD", ("mod", b.RequiredModName)) : null)).ToList();
            _view.SetList(rows, IndexOf(_browsing));
            if (_browsing.Choice != null) _view.SetGenreList(_browsing.Choice.Options.Select(o => new PickerList.Row(o.label, GenreRowColor)).ToList(), ChoiceIndex);
        }

        private static readonly Color GenreRowColor = new Color(0.85f, 0.9f, 0.95f);
    }
}
