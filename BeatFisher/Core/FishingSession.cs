using System;
using BeatFisher.Content;
using BeatFisher.Core.Fishing;
using BeatFisher.Configuration;
using BeatFisher.Data;
using BeatFisher.Feedback;
using BeatFisher.Input;
using BeatFisher.UI;
using BeatFisher.World;
using UnityEngine;
using Zenject;

namespace BeatFisher.Core
{
    internal enum FishingState
    {
        Idle,          // rod on the stand
        RodHeld,       // rod in hand, bobber hanging from the tip
        WindingUp,     // trigger held, waiting for the swing + release
        BobberFlight,  // bobber in the air
        Waiting,       // bobber on the water; fake nibbles, then the bite
        Bite,          // "!" is up: hook it now
        Fighting,      // fish on the line (catch minigame)
        Reeling,       // bobber coming back
        FishOnHook,    // caught fish dangling from the rod, showing its map
    }

    /// <summary>
    /// The fishing state machine and the conductor of its pieces (Core/Fishing): it calls them with methods and they report back
    /// with events, so the whole flow reads in <see cref="Initialize"/>. It keeps the rod in hand and on its stand, reeling and the master switch.
    /// </summary>
    internal class FishingSession : IInitializable, ITickable, IDisposable
    {
        private const float GrabDistance = 0.3f;
        // Putting the rod back is a little more forgiving: you're holding it, so the stand is easy to find
        private const float ReturnDistance = 0.35f;

        private const float ReelClickInterval = 0.07f;

        private readonly HandInput _input;
        private readonly FishingWorld _world;
        private readonly PluginConfig _config;
        private readonly ModeRules _mode;
        private readonly Loadout _loadout;
        private readonly Sfx _sfx;

        // Stand-in right hand for desktop testing: where a standing player would hold the rod, following the view
        private static readonly Vector3 DesktopHandOffset = new Vector3(0.25f, -0.35f, 0.3f);
        private static readonly Quaternion DesktopHandTilt = Quaternion.Euler(-20f, 0f, 0f);
        private Transform _desktopHand;
        private const float DesktopWindUpAngle = 50f;

        private float _nextReelClick;

        private bool _landingCatch;

        private readonly FishingMode _fishingMode;

        // The pieces (Core/Fishing)
        private readonly FishingContext _context;
        private readonly FishingDebug _debug;
        private readonly RodLoad _rodLoad;
        private readonly CastController _cast;
        private readonly CatchResolver _catch;
        private readonly BiteController _bite;
        private readonly FightController _fight;

        public FishingState State => _context.State;

        /// <summary>The hand holding the rod, or null if the rod is on its stand.</summary>
        public Hand? RodHand => _context.RodHand;

        public event Action<FishingState> StateChanged
        {
            add => _context.StateChanged += value;
            remove => _context.StateChanged -= value;
        }

        /// <summary>True while the rod is held by the desktop stand-in hand rather than a real controller.</summary>
        public bool RodOnDesktopHand => RodHand is Hand hand && _context.IsDesktopHand(hand);

        public FishingSession(HandInput input, FishingWorld world, PluginConfig config, Sfx sfx,
            FishingMode fishingMode, ModeRules mode, Loadout loadout,
            FishingContext context, FishingDebug debug, RodLoad rodLoad, CastController cast, CatchResolver catchResolver, BiteController bite, FightController fight)
        {
            _context = context;
            _debug = debug;
            _rodLoad = rodLoad;
            _cast = cast;
            _catch = catchResolver;
            _bite = bite;
            _fight = fight;
            _input = input;
            _world = world;
            _config = config;
            _mode = mode;
            _loadout = loadout;
            _sfx = sfx;
            _fishingMode = fishingMode;
        }

        public void Initialize()
        {
            _desktopHand = new GameObject("DesktopHand").transform;
            _desktopHand.SetParent(_world.Root, false);
            _fight.Build();

            _world.Bobber.Landed += OnBobberLanded;
            _world.Bobber.ReeledIn += OnBobberReeledIn;
            _catch.PutRodBackRequested += PutRodBack;
            _mode.ModeChanged += OnModeChanged;
            _mode.PondChanged += _bite.OnPondChanged;
            _loadout.RodChanged += _bite.OnPondChanged;
            _bite.Hooked += _fight.Start;
            _bite.ReelRequested += StartReeling;
            _bite.FishLost += _catch.Discard;
            _fight.FishEngaged += _catch.LoadPreview;
            _fight.ReelRequested += StartReeling;
            _fight.FishEscaped += _catch.GotAway;
            _fight.FishLanded += OnFishLanded;
        }

        public void Dispose()
        {
            _mode.ModeChanged -= OnModeChanged;
            _mode.PondChanged -= _bite.OnPondChanged;
            _loadout.RodChanged -= _bite.OnPondChanged;
            _bite.Hooked -= _fight.Start;
            _bite.ReelRequested -= StartReeling;
            _bite.FishLost -= _catch.Discard;
            _fight.FishEngaged -= _catch.LoadPreview;
            _fight.ReelRequested -= StartReeling;
            _fight.FishEscaped -= _catch.GotAway;
            _fight.FishLanded -= OnFishLanded;
            _world.Bobber.Landed -= OnBobberLanded;
            _world.Bobber.ReeledIn -= OnBobberReeledIn;
            _catch.PutRodBackRequested -= PutRodBack;
        }

        public void Tick()
        {
            if (!_world.IsBuilt) return;
            if (!ApplyEnabled()) return;
            if (!_input.Ready) return;
            _input.Update();
            UpdateDesktopHand();
            _debug.Tick();

            if (State == FishingState.Idle)
            {
                TryGrabRod();
                return;
            }

            var hand = RodHand.Value;

            // Follow a switch between the real controller and the desktop hand while holding the rod
            var anchor = HandAnchor(hand);
            if (_world.Rod.transform.parent != anchor)
                _world.Rod.AttachTo(anchor);

            // Grip again near the stand to put the rod back (not mid-download); grip elsewhere does nothing,
            // so a stray squeeze mid-fight can't drop the rod
            if (_input.GripDown(hand) && !_catch.Resolving && NearStand(hand))
            {
                PutRodBack();
                return;
            }

            switch (State)
            {
                case FishingState.RodHeld:
                    if (_input.TriggerDown(hand))
                        _cast.BeginWindUp();
                    else if (_mode.DeveloperMode && UnityEngine.Input.GetKeyDown(DebugKeys.QuickCast))
                        _cast.QuickCast();
                    break;

                case FishingState.WindingUp:
                    _cast.TickWindUp(hand);
                    break;

                case FishingState.Waiting:
                    _bite.TickWaiting(hand);
                    break;

                case FishingState.Bite:
                    _bite.TickBite(hand);
                    break;

                case FishingState.Fighting:
                    _fight.Tick(hand);
                    break;

                case FishingState.Reeling:
                    _rodLoad.TickReel();
                    if (Time.time >= _nextReelClick)
                    {
                        _nextReelClick = Time.time + ReelClickInterval;
                        _sfx.Play(SfxKind.Click, _world.Rod.transform.position, 0.5f, 0.9f + (float)_context.Rng.NextDouble() * 0.2f);
                    }
                    break;

                case FishingState.FishOnHook:
                    _rodLoad.TickHanging();
                    break;
            }
        }

        /// <summary>Follows the master switch: off puts everything away and hides the world. Returns whether to run.</summary>
        private bool ApplyEnabled()
        {
            bool enabled = _config.Enabled;
            var root = _world.Root.gameObject;
            if (root.activeSelf == enabled) return enabled;

            if (!enabled && !_catch.Resolving)
            {
                if (State != FishingState.Idle) PutRodBack();
                _world.Rod.ResetToStand();
                _world.Bobber.Hang(_world.Rod.Tip);
                _world.CaughtFish.HideImmediate();
                _catch.ClearFlight();
            }
            else if (!enabled)
            {
                return false;   // let a download in progress finish before switching off
            }
            root.SetActive(enabled);
            return enabled;
        }

        #region Rod

        private void TryGrabRod()
        {
            if (!_world.Rod.OnStand) return;
            for (int i = 0; i < 2; i++)
            {
                var hand = (Hand)i;
                if (!_input.GripDown(hand)) continue;

                var controller = _input.Controller(hand);
                bool inReach = Vector3.Distance(controller.position, _world.Rod.Grip.position) <= GrabDistance;
                // Desktop debug: the grip key grabs from anywhere
                if (!inReach && !UnityEngine.Input.GetKey(DebugKeys.Grip)) continue;

                _context.RodHand = hand;
                _world.Rod.AttachTo(HandAnchor(hand));
                _world.Bobber.Hang(_world.Rod.Tip);
                _world.Line.Slack = 0f;
                _context.SetState(FishingState.RodHeld);

                // The menu panels step aside while the rod is in hand
                _fishingMode.Enter();
                return;
            }
        }

        private bool NearStand(Hand hand)
        {
            // Desktop debug: the grip key puts the rod back from anywhere
            if (_context.IsDesktopHand(hand) || UnityEngine.Input.GetKey(DebugKeys.Grip)) return true;
            return Vector3.Distance(_input.Controller(hand).position, _world.Rod.StandGripPosition) <= ReturnDistance;
        }

        private Transform HandAnchor(Hand hand) =>
            _context.IsDesktopHand(hand) ? _desktopHand : _input.Controller(hand).viewAnchorTransform;

        private void UpdateDesktopHand()
        {
            // Tilt the rod back as the desktop cast charges, so the wind-up is visible
            var headRot = _input.HeadRotation;
            var tilt = DesktopHandTilt * Quaternion.Euler(-DesktopWindUpAngle * _cast.DesktopCharge, 0f, 0f);
            _desktopHand.SetPositionAndRotation(_input.HeadPosition + headRot * DesktopHandOffset, headRot * tilt);
        }

        private void PutRodBack()
        {
            if (State == FishingState.FishOnHook)
                _catch.Release();
            else if (State == FishingState.Fighting || State == FishingState.Bite)
                _catch.Discard(State == FishingState.Bite ? CatchOutcome.Missed : CatchOutcome.Escaped);
            else if (_landingCatch)
                _catch.Discard(CatchOutcome.Released);

            _context.RodHand = null;
            _landingCatch = false;

            _fishingMode.Exit();

            _world.Exclamation.Hide();
            _world.CatchBar.Hide();
            _world.Rod.ReturnToStand();
            _world.Bobber.Hang(_world.Rod.Tip);
            _world.Line.Slack = 0f;
            _context.SetState(FishingState.Idle);
        }

        #endregion

        private void OnBobberLanded(bool onWater)
        {
            if (State != FishingState.BobberFlight) return;

            var pos = _world.Bobber.transform.position;
            if (onWater)
            {
                SplashFx.Spawn(_world.Root, pos, 1f);
                _sfx.Play(SfxKind.Plop, pos);
                _world.Line.Slack = 0.12f;
                _bite.StartWaiting();
            }
            else
            {
                // Missed the lake: reel straight back in
                StartReeling();
            }
        }


        /// <summary>
        /// The mode changed mid-bite or mid-fight: the fish belongs to the other mode's journal, so it slips off the
        /// hook unrecorded. A fish already landed (on the hook) is kept by the new mode.
        /// </summary>
        private void OnModeChanged()
        {
            if (State != FishingState.Bite && State != FishingState.Fighting) return;
            var pos = _world.Bobber.transform.position;
            _world.CatchBar.Hide();
            FloatingText.Spawn(_world.Root, pos + Vector3.up * 0.5f, Loc.Get("BF_POP_SLIPPED"), FishingPops.Missed);
            _catch.DropUnrecorded();
            StartReeling();
        }

        /// <summary>The landed fish comes in on the bobber, to be shown on the hook.</summary>
        private void OnFishLanded() => _landingCatch = _context.CurrentFish != null;

        private void StartReeling()
        {
            _world.Exclamation.Hide();
            _world.Bobber.ReelIn();
            _world.Line.Slack = 0.03f;
            _nextReelClick = Time.time;
            _rodLoad.BeginEmptyReel();   // (LandFish loads it for a catch)
            _context.SetState(FishingState.Reeling);
        }

        private void OnBobberReeledIn()
        {
            if (State != FishingState.Reeling) return;
            _world.Line.Slack = 0f;

            if (_landingCatch && _context.CurrentFish != null)
            {
                _landingCatch = false;
                _catch.ShowOnHook();
                return;
            }

            _context.SetState(FishingState.RodHeld);
        }

    }
}
