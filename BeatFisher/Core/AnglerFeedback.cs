using System;
using System.Collections.Generic;
using System.Linq;
using BeatFisher.Content;
using BeatFisher.Data;
using BeatFisher.Feedback;
using BeatFisher.Fish;
using BeatFisher.World;
using UnityEngine;
using Zenject;

namespace BeatFisher.Core
{
    /// <summary>
    /// Shows XP awards in the world: a "+N XP" pop, the progress painted on the pier, and for level ups a fanfare
    /// with confetti and a banner floating past the end of the dock, below the menu panels. The banner stays up at least
    /// <see cref="BannerMinTime"/>, then fades once the player casts or the rod is on the stand (so a level up from
    /// clearing a map just fades after that time). It goes straight away when a fight starts. Awards that arrive while
    /// the menu is hidden wait until it's back.
    /// </summary>
    internal class AnglerFeedback : IInitializable, ITickable, IDisposable
    {
        public static readonly Color XpColor =new Color(0.55f, 0.9f, 1f);
        private static readonly Color LevelUpColor = new Color(1f, 0.82f, 0.4f);
        // Menu just came back: give the scene transition a moment before celebrating
        private const float ReturnGrace = 1.2f;
        // A cast or putting the rod away right after leveling up still leaves the banner up this long
        private const float BannerMinTime = 8f;
        // The banner floats this high, this far past the end of the dock
        private const float BannerHeight = 0.7f;
        private const float BannerPastDock = 0.5f;
        // The banner's unlock line: this size up to this many characters, then smaller in proportion down to the minimum
        private const int UnlockSizePercent = 45;
        private const int UnlockFullSizeChars = 45;
        private const int UnlockMinSizePercent = 25;

        private readonly Angler _angler;
        private readonly FishingWorld _world;
        private readonly Sfx _sfx;
        private readonly ModeRules _mode;
        private readonly FishingSession _session;
        private readonly MilestoneTracker _milestones;
        private readonly List<(XpGain gain, float showAt)> _queue = new List<(XpGain, float)>();
        // Completed milestones waiting for their banner: they don't replace a level-up's
        private readonly Queue<Milestone> _milestoneQueue = new Queue<Milestone>();
        private float _visibleSince = -1f;

        private FloatingText _banner;
        private float _bannerShownAt;
        // Cast, or the rod on the stand, since the banner went up: it may go once its time is up
        private bool _bannerReleased;

        public AnglerFeedback(Angler angler, FishingWorld world, Sfx sfx, ModeRules mode, FishingSession session, MilestoneTracker milestones)
        {
            _milestones = milestones;
            _angler = angler;
            _world = world;
            _sfx = sfx;
            _mode = mode;
            _session = session;
        }

        public void Initialize()
        {
            _angler.XpGained += OnXpGained;
            _mode.ModeChanged += RefreshPierSign;
            _session.StateChanged += OnStateChanged;
            _milestones.Completed += _milestoneQueue.Enqueue;
            RefreshPierSign();
        }

        public void Dispose()
        {
            _angler.XpGained -= OnXpGained;
            _mode.ModeChanged -= RefreshPierSign;
            _session.StateChanged -= OnStateChanged;
            _milestones.Completed -= _milestoneQueue.Enqueue;
        }

        private void OnXpGained(XpGain gain) => _queue.Add((gain, Time.time + gain.Delay));

        private void OnStateChanged(FishingState state)
        {
            if (_banner == null) return;
            if (state == FishingState.Fighting) DismissBanner();
            else if (state == FishingState.BobberFlight || state == FishingState.Idle) _bannerReleased = true;
        }

        private void RefreshPierSign()
        {
            if (_mode.IsFreePlay) _world.PierSign.SetFreePlay();
            else _world.PierSign.Set(_angler.Level, _angler.Title, _angler.XpIntoLevel, _angler.XpForNextLevel);
        }

        public void Tick()
        {
            if (!_world.IsBuilt) return;
            if (_banner != null && _bannerReleased && Time.time - _bannerShownAt >= BannerMinTime)
                DismissBanner();

            if (!_world.Root.gameObject.activeInHierarchy)
            {
                _visibleSince = -1f;
                return;
            }
            if (_visibleSince < 0f) _visibleSince = Time.time;
            if (Time.time - _visibleSince < ReturnGrace) return;

            // After any XP pops and with no banner up, and not mid-fight, where a banner would go straight away
            if (_queue.Count == 0)
            {
                if (_milestoneQueue.Count > 0 && _banner == null && _session.State != FishingState.Fighting)
                    ShowMilestoneBanner(_milestoneQueue.Dequeue());
                return;
            }

            for (int i = 0; i < _queue.Count; i++)
            {
                if (Time.time < _queue[i].showAt) continue;
                var gain = _queue[i].gain;
                _queue.RemoveAt(i);
                Show(gain);
                return;   // one per frame keeps stacked awards from overlapping exactly
            }
        }

        private void Show(XpGain gain)
        {
            // A catch shows its XP in its own pop
            if (!gain.Quiet)
            {
                Vector3 pos = gain.Position ?? InFrontOfPlayer(2.2f, 0.1f);
                string text = Loc.Get("BF_POP_XP", ("xp", gain.Amount));
                if (!string.IsNullOrEmpty(gain.Reason)) text += $"\n<size=55%>{gain.Reason}</size>";
                FloatingText.Spawn(_world.Root, pos, text, XpColor, 0.9f, 2f);
            }
            RefreshPierSign();

            if (gain.LeveledUp) ShowBanner(gain.OldLevel, gain.NewLevel);
        }

        /// <summary>A sample banner for the next level, for the Developer tab. Awards nothing.</summary>
        public void ShowTestBanner() => ShowBanner(_angler.Level, _angler.Level + 1);

        private void ShowBanner(int oldLevel, int newLevel)
        {
            // Everything unlocked on the way (awards only come in Career)
            var unlocks = Unlockables.UnlocksBetween(oldLevel, newLevel).Select(u => (u.name, u.color));
            Celebrate($"{Loc.Get("BF_POP_LEVEL_UP")}\n<size=60%>{Loc.Get("BF_UI_LEVEL_TITLE", ("level", newLevel), ("title", XpRules.TitleFor(newLevel)))}</size>{UnlockLine(unlocks)}");
        }

        private void ShowMilestoneBanner(Milestone milestone)
        {
            var unlocks = Unlockables.UnlocksFor(milestone).Select(u => (u.name, u.color));
            Celebrate(milestone.Banner + UnlockLine(unlocks));
        }

        /// <summary>"New! A · B · C" on one line, each name in its color, or nothing if the list is empty.</summary>
        private static string UnlockLine(IEnumerable<(string name, Color color)> unlocks)
        {
            var items = unlocks.ToList();
            if (items.Count == 0) return "";

            const string separator = " · ";
            // Word wrap is off, so a jump over several levels has to shrink to stay in view (measured without the color tags)
            int length = Loc.Get("BF_POP_NEW_UNLOCKS", ("items", string.Join(separator, items.Select(u => u.name)))).Length;
            int size = Mathf.Max(UnlockMinSizePercent, UnlockSizePercent * Mathf.Min(length, UnlockFullSizeChars) / length);
            var names = items.Select(u => $"<color=#{ColorUtility.ToHtmlStringRGB(u.color)}>{u.name}</color>");
            return $"\n<size={size}%>{Loc.Get("BF_POP_NEW_UNLOCKS", ("items", string.Join(separator, names)))}</size>";
        }

        private void Celebrate(string banner)
        {
            // Over the water past the dock: in front of the player it would sit behind the menu panels
            Vector3 celebrate = _world.Root.TransformPoint(new Vector3(0f, BannerHeight, LakeDecor.DockEndZ + BannerPastDock));
            DismissBanner();
            _banner = FloatingText.SpawnHeld(_world.Root, celebrate, banner, LevelUpColor, 1.6f, tiltToPlayer: true);
            _bannerShownAt = Time.time;
            _bannerReleased = _session.State == FishingState.Idle;
            Confetti.Burst(_world.Root, celebrate + Vector3.down * 0.1f);
            _sfx.Play(SfxKind.Fanfare, celebrate);
        }

        private void DismissBanner()
        {
            if (_banner != null) _banner.Dismiss();
            _banner = null;
        }

        private static Vector3 InFrontOfPlayer(float distance, float height)
        {
            var cam = Camera.main;
            if (cam == null) return new Vector3(0f, 1.5f + height, distance);
            var forward = cam.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            return cam.transform.position + forward.normalized * distance + Vector3.up * height;
        }
    }
}
