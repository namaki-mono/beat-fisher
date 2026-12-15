using System;
using System.Collections.Generic;
using System.Linq;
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
    /// The rod container beside the rod stand (in the rod container skin in use) plus a floating
    /// picker beside it (← name →, a 7-segment bar per stat and a one-line description; closed, just the name and bars).
    /// The container holds every unlocked rod and lifts
    /// the picked one. The picker browses every rod: an unlocked one is picked at once, a locked one (Career) just shows
    /// when it unlocks. Clicking the container closes it and shrinks the picker to the rod in use; clicking again opens it.
    /// The rod on the stand always dresses as the rod in use.
    /// </summary>
    internal class RodRack : IInitializable, ITickable, IDisposable
    {

        private const float PanelScale = 0.01f;
        private const float PanelMoveSpeed = 8f;

        private readonly PluginConfig _config;
        private readonly ModeRules _mode;
        private readonly Unlocks _unlocks;
        private readonly Loadout _loadout;
        private readonly CosmeticPrefs _cosmetics;
        private readonly Angler _angler;
        private readonly FishingWorld _world;
        private readonly Sfx _sfx;
        private RodHolderModel _model;
        private string _modelStyle;
        private FloatingScreen _screen;
        private FloatingScreen _hitScreen;
        private RodRackViewController _view;
        /// <summary>The rod the panel shows: the one in use, or a locked one being looked at (null = the one in use).</summary>
        private RodType _browsing;

        public RodRack(PluginConfig config, ModeRules mode, Unlocks unlocks, Loadout loadout, CosmeticPrefs cosmetics, Angler angler, FishingWorld world, Sfx sfx)
        {
            _config = config;
            _mode = mode;
            _unlocks = unlocks;
            _loadout = loadout;
            _cosmetics = cosmetics;
            _angler = angler;
            _world = world;
            _sfx = sfx;
        }

        /// <summary>The container's look: the rod container skin in use (2.7g).</summary>
        private string Style => _cosmetics.CurrentSkin(SkinKind.RodContainer).Id;

        private Vector3 PanelPosition => _model.transform.TransformPoint(_model.PanelOffset(_config.RodHolderOpen));

        public void Initialize()
        {
            _world.Rod.SetStandHeight(_config.RodStandHeight);
            BuildModel();

            Vector3 pos = PanelPosition;
            _screen = FloatingScreen.CreateFloatingScreen(new Vector2(52f, 50f), false, pos, PanelRotation(pos));
            _screen.name = "BeatFisher_RodRack";
            _view = BeatSaberUI.CreateViewController<RodRackViewController>();
            _view.Cycle += OnCycle;
            _view.Picked += OnPicked;
            _view.Expanded = _config.RodHolderOpen;
            _screen.SetRootViewController(_view, HMUI.ViewController.AnimationType.None);
            _screen.transform.localScale = Vector3.one * PanelScale;

            _hitScreen = DockPanels.CreateHitScreen("BeatFisher_RodHolderDoor", _model.HitSize, Vector3.zero, Quaternion.identity, PanelScale, ToggleOpen);
            PlaceHitArea();

            _loadout.RodChanged += Refresh;
            _mode.ModeChanged += OnUnlocksChanged;
            _loadout.ContentReloaded += OnContentReloaded;
            _angler.XpGained += OnXpGained;
            Refresh();
        }

        /// <summary>The rods were rebuilt: show the new copy of the one on display (<see cref="Loadout.RodChanged"/> refreshes the rest).</summary>
        private void OnContentReloaded()
        {
            if (_browsing == null) return;
            _browsing = RodType.Find(_browsing.Id);
            if (_browsing.Retired) _browsing = null;
        }

        private void BuildModel()
        {
            if (_model != null) UnityEngine.Object.Destroy(_model.gameObject);
            _modelStyle = Style;
            _model = RodHolderModel.Create(_modelStyle, _world.Root, _config.RodHolderOpen);
        }

        private void PlaceHitArea()
        {
            var box = _model.transform;
            ((RectTransform)_hitScreen.transform).sizeDelta = _model.HitSize;
            _hitScreen.transform.SetPositionAndRotation(box.TransformPoint(_model.HitOffset), box.rotation);
        }

        private static Quaternion PanelRotation(Vector3 pos)
        {
            Vector3 facing = pos - new Vector3(0f, pos.y, 0f);   // the player stands at the origin
            return Quaternion.LookRotation(facing) * Quaternion.Euler(15f, 0f, 0f);
        }

        public void Tick()
        {
            if (!_world.IsBuilt)
            {
                DockPanels.FollowWorld(_world.Root, _screen, _hitScreen);   // the root is inactive, so this hides them
                return;
            }
            if (_model == null) return;

            // Comfort setting: the stand follows the Rod Stand Height slider live (no-op when unchanged)
            _world.Rod.SetStandHeight(_config.RodStandHeight);

            // A new skin picked (or unlocked, or the mode changed): swap the container
            if (Style != _modelStyle)
            {
                BuildModel();
                PlaceHitArea();
                Refresh();
            }

            // Glide the panel to its spot beside the container (e.g. after the look is swapped)
            if (_screen != null)
            {
                var t = _screen.transform;
                Vector3 target = PanelPosition;
                t.position = Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-PanelMoveSpeed * Time.deltaTime));
                t.rotation = PanelRotation(target);
            }

            // The Mini pond has no dock: no container, so the rod in use can't be swapped
            bool shown = Lake.Shape.HasDock;
            if (_model.gameObject.activeSelf != shown) _model.gameObject.SetActive(shown);
            DockPanels.FollowWorld(_world.Root, shown, _screen, _hitScreen);
        }

        public void Dispose()
        {
            _loadout.RodChanged -= Refresh;
            _mode.ModeChanged -= OnUnlocksChanged;
            _loadout.ContentReloaded -= OnContentReloaded;
            _angler.XpGained -= OnXpGained;
            if (_view != null)
            {
                _view.Cycle -= OnCycle;
                _view.Picked -= OnPicked;
                UnityEngine.Object.Destroy(_view.gameObject);
            }
            if (_screen != null) UnityEngine.Object.Destroy(_screen.gameObject);
            if (_hitScreen != null) UnityEngine.Object.Destroy(_hitScreen.gameObject);
        }

        private void ToggleOpen()
        {
            if (!Lake.Shape.HasDock) return;
            bool open = !_config.RodHolderOpen;
            _config.RodHolderOpen = open;
            _model.SetOpen(open);
            _view.Expanded = open;
            // Closed, the picker shows the rod in use (not a locked one left on display)
            if (!open) _browsing = null;
            Refresh();
            _sfx.Play(SfxKind.Click, _model.transform.position, 0.8f, open ? 1.1f : 0.8f);
        }

        private void OnXpGained(XpGain gain)
        {
            if (gain.LeveledUp) OnUnlocksChanged();
        }

        /// <summary>A level up or mode change: a locked rod on display may have just unlocked (or the other way round).</summary>
        private void OnUnlocksChanged()
        {
            if (_browsing != null && _browsing != _loadout.CurrentRod && _unlocks.IsUnlocked(_browsing))
                _loadout.SetRod(_browsing);   // raises RodChanged → Refresh
            else
                Refresh();
        }

        private void OnCycle(int step)
        {
            int count = RodType.All.Count;
            int index = Math.Max(0, IndexOf(_browsing ?? _loadout.CurrentRod));
            Browse(DockPanels.Cycle(index, step, count));
        }

        private void OnPicked(int index)
        {
            if (index >= 0 && index < RodType.All.Count) Browse(index);
        }

        /// <summary>Shows a rod, picking it if it's unlocked.</summary>
        private void Browse(int index)
        {
            if (!Lake.Shape.HasDock) return;
            _browsing = RodType.All[index];
            if (_unlocks.IsUnlocked(_browsing))
                _loadout.SetRod(_browsing);   // raises RodChanged → Refresh
            else
                Refresh();
            _sfx.Play(SfxKind.Click, _model.transform.position, 0.8f, 1.3f);
        }

        private static int IndexOf(RodType rod)
        {
            for (int i = 0; i < RodType.All.Count; i++)
                if (RodType.All[i] == rod) return i;
            return -1;
        }

        /// <summary>
        /// The rod on the stand is always the one in use; the container holds the unlocked rods with the picked one lifted
        /// (none while a locked rod is on display); the panel shows the one being looked at (maybe locked).
        /// </summary>
        private void Refresh()
        {
            var rod = _loadout.CurrentRod;
            _world.Rod.SetLook(rod.Handle, rod.Reel, rod.Blank, rod.Thickness);

            var shown = _browsing ?? rod;
            bool unlocked = _unlocks.IsUnlocked(shown);
            List<RodType> owned = RodType.All.Where(_unlocks.IsUnlocked).ToList();
            _model.SetRods(owned, unlocked ? shown : null);
            _view.Show(shown, unlocked ? null : _unlocks.LockedNote(shown));
            var rows = RodType.All.Select(r => new PickerList.Row(r.Name, r.Reel, _unlocks.IsUnlocked(r) ? null : _unlocks.LockedLabel(r))).ToList();
            _view.SetList(rows, IndexOf(shown));
        }
    }
}
