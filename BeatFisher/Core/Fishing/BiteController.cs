using System;
using BeatFisher.BeatSaver;
using BeatFisher.Configuration;
using BeatFisher.Content;
using BeatFisher.Data;
using BeatFisher.Feedback;
using BeatFisher.Fish;
using BeatFisher.Input;
using BeatFisher.Minigame;
using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Core.Fishing
{
    /// <summary>
    /// The bobber on the water, up to the hook: takes a fish from the pond, plays out the nibbles and the bite, and watches for a
    /// hook attempt (a sharp upward flick of the rod tip, or the trigger).
    /// </summary>
    internal class BiteController
    {
        private const float FlickSpan = 0.08f;      // a flick has to keep its speed this long (not one jittery frame)
        private const float NotBitingNoticeDelay = 8f;
        // "Hooked!" is about a meter wide: centered this far left of the bobber it ends before the catch bar starts
        private const float HookPopSide = 0.55f;

        private readonly FishingContext _context;
        private readonly FishingTelemetry _telemetry;
        private readonly HandInput _input;
        private readonly FishingWorld _world;
        private readonly PluginConfig _config;
        private readonly Loadout _loadout;
        private readonly DevCheats _cheats;
        private readonly MapPrefetcher _pond;
        private readonly RodLoad _rodLoad;
        private readonly Haptics _haptics;
        private readonly Sfx _sfx;
        private readonly VelocityTracker _tipTracker = new VelocityTracker();

        private BiteSchedule _schedule;
        private float _waitTime;
        private int _nextNibble;
        private float _nibbleUntil;
        private float _biteWindowEnd;
        private bool _notBitingShown;

        public BiteController(FishingContext context, FishingTelemetry telemetry, HandInput input, FishingWorld world, PluginConfig config, Loadout loadout,
            DevCheats cheats, MapPrefetcher pond, RodLoad rodLoad, Haptics haptics, Sfx sfx)
        {
            _context = context;
            _telemetry = telemetry;
            _input = input;
            _world = world;
            _config = config;
            _loadout = loadout;
            _cheats = cheats;
            _pond = pond;
            _rodLoad = rodLoad;
            _haptics = haptics;
            _sfx = sfx;
        }

        /// <summary>The fish is on: the fight starts.</summary>
        public event Action<Hand> Hooked;
        /// <summary>A trigger press with no bite yet reels the bobber in.</summary>
        public event Action ReelRequested;
        /// <summary>The fish is lost this way (spooked, missed).</summary>
        public event Action<CatchOutcome> FishLost;

        /// <summary>
        /// A fish that was circling (taken from the pond but never bit) for a bait that's no longer on the hook (or
        /// another mode, forced family or rod) swims off, so the next bite matches. It never bit, so it isn't recorded.
        /// </summary>
        private void DropStaleFish()
        {
            if (!CurrentFishStale) return;
            Plugin.Log.Info($"The pond or rod changed, so {_context.CurrentFish} swims off.");
            _context.CurrentFish.Dispose();
            _context.CurrentFish = null;
        }

        private bool CurrentFishStale => _context.CurrentFish != null &&
            (_context.CurrentFish.PondKey != _loadout.PondKey || _context.CurrentFish.RodId != _loadout.CurrentRod.Id);

        /// <summary>A fish circling the bobber for the old pond (or rod) swims off right away (its tell with it).</summary>
        public void OnPondChanged()
        {
            if (_context.State != FishingState.Waiting || !CurrentFishStale) return;
            DropStaleFish();
            _world.TraitTell.Stop();
        }

        /// <summary>
        /// Takes the next fish from the pond and gives it the catch difficulty's and the rod's weight and the rod's perks
        /// (once: it may circle for a few casts).
        /// </summary>
        private bool TakeFish()
        {
            bool taken = _pond.TryTake(out var fish);
            _context.CurrentFish = fish;
            if (!taken) return false;
            var rod = _loadout.CurrentRod;
            _context.CurrentFish.RodId = rod.Id;
            var profile = _context.CurrentFish.Profile;
            profile.WeightKg = (float)Math.Round(profile.WeightKg * CatchTuning.For(_config.Difficulty).WeightScale * rod.WeightMultiplier, 1);
            // More rolls for a fish that got no trait (the Lucky Rod: traits and Golden about 2.5× as often)
            for (int i = 0; i < rod.TraitRerolls && profile.Trait == FishTrait.None; i++)
                FishTraits.Apply(profile, FishTraits.Roll(_context.CurrentFish.Species?.Family, _context.Rng));
            return true;
        }

        public void StartWaiting()
        {
            DropStaleFish();
            if (_context.CurrentFish == null && TakeFish())
                Plugin.Log.Info($"A fish is circling: {_context.CurrentFish}");
            _cheats.ApplyForcedTrait(_context.CurrentFish);
            if (_context.CurrentFish != null)
                _world.TraitTell.Begin(_context.CurrentFish.Profile.Trait);

            _notBitingShown = false;
            _schedule = _cheats.InstantBite ? BiteSchedule.Instant() : BiteSchedule.Create(_loadout.WaitTime, _context.Rng);
            _waitTime = 0f;
            _nextNibble = 0;
            _nibbleUntil = -1f;
            _tipTracker.Reset();
            _telemetry.FlickPeak = 0f;
            _context.SetState(FishingState.Waiting);
        }

        /// <summary>
        /// A hook attempt is a sharp upward flick of the rod tip, or a trigger press.
        /// The desktop hand follows mouse-look, so only the trigger (Space) counts there.
        /// </summary>
        private bool HookAttempted(Hand hand)
        {
            if (_input.TriggerDown(hand))
            {
                _telemetry.LastHookBy = "trigger";
                return true;
            }
            if (_context.IsDesktopHand(hand)) return false;

            _tipTracker.Sample(_world.Rod.AimTip.position, Time.time, Time.deltaTime);
            float up = _tipTracker.AverageVelocity(Time.time, FlickSpan).y;
            _telemetry.FlickPeak = Mathf.Max(_telemetry.FlickPeak, up);
            _telemetry.LastHookBy = $"flick {up:F1} m/s";
            return up >= _config.HookFlickSpeed;
        }

        public void TickWaiting(Hand hand)
        {
            _waitTime += Time.deltaTime;

            if (HookAttempted(hand))
            {
                // Jumping at a nibble scares the fish. Otherwise only the trigger reels in, so waving the rod is free.
                if (Time.time < _nibbleUntil)
                {
                    Spook();
                    return;
                }
                if (_telemetry.LastHookBy == "trigger")
                {
                    _telemetry.LastHook = "reeled in by trigger (no bite yet)";
                    ReelRequested?.Invoke();
                    return;
                }
            }

            if (_nextNibble < _schedule.Nibbles.Count && _waitTime >= _schedule.Nibbles[_nextNibble])
            {
                _nextNibble++;
                Nibble(hand);
            }

            if (_waitTime >= _schedule.BiteAt)
            {
                // No map ready yet (slow or no network, or no installed maps): the fish just aren't biting
                DropStaleFish();
                if (_context.CurrentFish == null && !TakeFish())
                {
                    if (!_notBitingShown && _waitTime >= _schedule.BiteAt + NotBitingNoticeDelay)
                    {
                        _notBitingShown = true;
                        FloatingText.Spawn(_world.Root, _world.Bobber.transform.position + Vector3.up * 0.5f, NotBitingText(), FishingPops.Missed);
                    }
                    return;
                }
                StartBite(hand);
            }
        }

        private string NotBitingText()
        {
            if (_pond.Online) return Loc.Get("BF_POP_SHY");
            return _loadout.CurrentBait.FromOwnedMaps
                ? $"{Loc.Get("BF_POP_NO_OWNED")}\n<size=60%>{Loc.Get("BF_POP_NO_OWNED_WHY")}</size>"
                : $"{Loc.Get("BF_POP_OFFLINE")}\n<size=60%>{Loc.Get("BF_POP_OFFLINE_WHY")}</size>";
        }

        private void Nibble(Hand hand)
        {
            var pos = _world.Bobber.transform.position;
            _nibbleUntil = Time.time + Tuning.Current.Bites.NibbleWindow;
            _world.Bobber.Dip(0.025f);
            _rodLoad.Slack();
            _world.Rod.Jolt(0.12f);   // a little twitch at the tip
            SplashFx.Spawn(_world.Root, pos, 0.35f, ringCount: 1, dropCount: 0);
            _sfx.Play(SfxKind.Plip, pos, 0.8f, 0.9f + (float)_context.Rng.NextDouble() * 0.25f);
            _haptics.Play(hand, HapticKind.Nibble);
        }

        private void Spook()
        {
            var pos = _world.Bobber.transform.position;
            FloatingText.Spawn(_world.Root, pos + Vector3.up * 0.5f, Loc.Get("BF_POP_SPOOKED"), FishingPops.Spooked);
            SplashFx.Spawn(_world.Root, pos, 0.5f, ringCount: 2, dropCount: 3);
            _sfx.Play(SfxKind.Spook, pos);
            Plugin.Log.Info("Fish spooked by an early hook attempt.");
            _telemetry.LastHook = $"<color=#ffb36b>spooked</color> by {_telemetry.LastHookBy} during a nibble";
            FishLost?.Invoke(CatchOutcome.Spooked);
            StartWaiting();
        }

        private void StartBite(Hand hand)
        {
            var pos = _world.Bobber.transform.position;
            _biteWindowEnd = Time.time + Tuning.Current.Bites.BiteWindow;
            _world.Exclamation.Show(_world.Bobber.transform);
            SplashFx.Spawn(_world.Root, pos, 0.7f, ringCount: 2, dropCount: 5);
            _sfx.Play(SfxKind.Ding, pos);
            _sfx.Play(SfxKind.Plop, pos, 0.7f, 1.2f);
            _haptics.Play(hand, HapticKind.Bite);
            _rodLoad.Slack();
            _world.Rod.Jolt(0.25f);
            _tipTracker.Reset();
            _telemetry.IdleFlickPeak = _telemetry.FlickPeak;
            _telemetry.FlickPeak = 0f;
            _context.SetState(FishingState.Bite);
        }

        public void TickBite(Hand hand)
        {
            // Hold the bobber under while the fish has it (and the rod tip down a little)
            _world.Bobber.Dip(0.06f);
            _rodLoad.Bite();

            if (HookAttempted(hand))
            {
                _telemetry.LastHook = $"<color=#8be08a>hooked</color> by {_telemetry.LastHookBy}";
                SetHook(hand);
                return;
            }

            if (Time.time >= _biteWindowEnd)
            {
                var pos = _world.Bobber.transform.position;
                _world.Exclamation.Hide();
                FloatingText.Spawn(_world.Root, pos + Vector3.up * 0.5f, Loc.Get("BF_POP_GOT_AWAY"), FishingPops.Missed);
                _sfx.Play(SfxKind.Spook, pos, 0.7f, 0.8f);
                Plugin.Log.Info("Missed the bite.");
                _telemetry.LastHook = $"<color=#ff8080>missed</color>: best flick {_telemetry.FlickPeak:F1} m/s (need {_config.HookFlickSpeed:F1})";
                FishLost?.Invoke(CatchOutcome.Missed);
                StartWaiting();
            }
        }

        private void SetHook(Hand hand)
        {
            var pos = _world.Bobber.transform.position;
            _world.Exclamation.Hide();
            // One pop with the trait under "Hooked!", left of the bobber: the catch bar comes up on its right.
            // (An instant catch says it all in the catch pop instead.)
            if (!_cheats.InstantCatch)
            {
                var trait = _context.CurrentFish?.Profile.Trait ?? FishTrait.None;
                string text = Loc.Get("BF_POP_HOOKED");
                if (trait != FishTrait.None) text += $"\n<size=70%>{FishingPops.Colored(Loc.Get("BF_POP_TRAIT", ("trait", FishTraits.Name(trait))), FishTraits.Color(trait))}</size>";
                FloatingText.Spawn(_world.Root, pos + Vector3.up * 0.6f - PlayerRight(pos) * HookPopSide, text, FishingPops.Hooked, 1.3f);
            }
            _sfx.Play(SfxKind.Hook, pos);
            _haptics.Play(hand, HapticKind.Hook);
            _world.Line.Slack = 0f;
            _rodLoad.Slack();
            _world.Rod.Jolt(0.45f);   // the rod snaps into a bend as the hook sets
            Hooked?.Invoke(hand);
        }

        /// <summary>The player's right, flat, looking at <paramref name="target"/> (the side the catch bar sits on).</summary>
        private static Vector3 PlayerRight(Vector3 target)
        {
            var cam = Camera.main;
            Vector3 toTarget = cam == null ? Vector3.forward : target - cam.transform.position;
            toTarget.y = 0f;
            return toTarget.sqrMagnitude < 0.0001f ? Vector3.right : Vector3.Cross(Vector3.up, toTarget.normalized);
        }
    }
}
