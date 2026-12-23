using System;
using System.Collections.Generic;
using BeatFisher.BeatSaver;
using BeatFisher.Configuration;
using BeatFisher.Content;
using BeatFisher.Data;
using BeatFisher.Feedback;
using BeatFisher.Fish;
using BeatFisher.Input;
using BeatFisher.Minigame;
using BeatFisher.Minigame.Traits.Views;
using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Core.Fishing
{
    /// <summary>
    /// The fight, from the hook to the fish landed or lost: runs the catch minigame against the player's input, drives the bar, the
    /// rod's bend and the bobber, and pays the XP. <see cref="CatchMinigame"/> holds the fight's rules; this connects it to the world.
    /// </summary>
    internal class FightController
    {
        // Pause between hooking and the minigame starting, so the rod can settle before tilt calibrates
        private const float FightSettleTime = 0.6f;
        // The catch pop carries the weight, trait and XP too, so it stays up a second longer than other pops
        private const float CatchPopTime = 2.4f;

        private readonly FishingContext _context;
        private readonly FishingTelemetry _telemetry;
        private readonly HandInput _input;
        private readonly FishingWorld _world;
        private readonly PluginConfig _config;
        private readonly Loadout _loadout;
        private readonly DevCheats _cheats;
        private readonly RodLoad _rodLoad;
        private readonly Angler _angler;
        private readonly Haptics _haptics;
        private readonly Sfx _sfx;

        private FishProfile _fish;
        private CatchMinigame _minigame;
        private IBarInput _barInput;
        private float _fightSettle;
        private Transform _barAnchor;
        private Vector3 _fightOffset;
        private float _fightTime, _zoneTime;   // for the perfect-catch bonus
        private float _nextReelClick;
        private float _nextTug;
        private TraitReactions _reactions;

        public FightController(FishingContext context, FishingTelemetry telemetry, HandInput input, FishingWorld world, PluginConfig config, Loadout loadout,
            DevCheats cheats, RodLoad rodLoad, Angler angler, Haptics haptics, Sfx sfx)
        {
            _context = context;
            _telemetry = telemetry;
            _input = input;
            _world = world;
            _config = config;
            _loadout = loadout;
            _cheats = cheats;
            _rodLoad = rodLoad;
            _angler = angler;
            _haptics = haptics;
            _sfx = sfx;
        }

        /// <summary>The fight is on (or skipped by a cheat): the fish's song should start loading.</summary>
        public event Action<PondFish> FishEngaged;
        /// <summary>The bobber should come back.</summary>
        public event Action ReelRequested;
        /// <summary>The fish got off the line here.</summary>
        public event Action<Vector3> FishEscaped;
        /// <summary>The fish was landed, and is coming in on the bobber.</summary>
        public event Action FishLanded;

        /// <summary>Builds what the fight needs in the world, once the world exists.</summary>
        public void Build()
        {
            _barAnchor = new GameObject("CatchBarAnchor").transform;
            _barAnchor.SetParent(_world.Root, false);
            _reactions = new TraitReactions { Sfx = _sfx, Haptics = _haptics, Rod = _world.Rod, WorldRoot = _world.Root };
        }

        // Casting spot: fish hooked out toward the lake's center run bigger and a little feistier, those by the shore smaller

        /// <summary>
        /// Scales a fish by where it bit: weight ±20% and fight difficulty ±10% from the shore to the lake's center,
        /// each with a little randomness on top. Applied once, after the rod's perks and any trait.
        /// </summary>
        private void ApplyDepth(FishProfile fish, Vector3 bobberPos)
        {
            float r = Lake.ShoreDistance01(bobberPos);
            float depth = 1f - 2f * r;   // +1 at the center, -1 at the shore
            var spot = Tuning.Current.CastingSpot;
            float weight = (1f + spot.WeightRange * depth) * Mathf.Lerp(1f - spot.WeightNoise, 1f + spot.WeightNoise, (float)_context.Rng.NextDouble());
            float difficulty = (1f + spot.FightRange * depth) * Mathf.Lerp(1f - spot.FightNoise, 1f + spot.FightNoise, (float)_context.Rng.NextDouble());
            fish.WeightKg = Mathf.Max(0.1f, (float)Math.Round(fish.WeightKg * weight, 1));
            fish.Difficulty = Mathf.Clamp(fish.Difficulty * difficulty, 0.05f, 1f);
            Plugin.Log.Info($"Casting spot: {r:F2} from the center (0) to the shore (1): weight ×{weight:F2}, fight ×{difficulty:F2}.");
        }

        public void Start(Hand hand)
        {
            _cheats.ApplyForcedTrait(_context.CurrentFish);
            _fish = _context.CurrentFish?.Profile ?? FishProfileFactory.Random(_context.Rng);
            _rodLoad.Fish = _fish;
            if (_context.CurrentFish == null || !_context.CurrentFish.DepthApplied)
            {
                ApplyDepth(_fish, _world.Bobber.RestPosition);
                if (_context.CurrentFish != null) _context.CurrentFish.DepthApplied = true;
            }
            if (_cheats.InstantCatch)
            {
                // Developer cheat: straight from the hook to the catch
                Plugin.Log.Info($"Instant catch: {_fish}");
                if (_context.CurrentFish != null)
                    FishEngaged?.Invoke(_context.CurrentFish);
                _fightTime = _zoneTime = 0f;
                LandFish(hand, _world.Bobber.transform.position);
                return;
            }
            _minigame = new CatchMinigame(_fish, CatchTuning.For(_config.Difficulty), _loadout.FightLength, _context.Rng, _loadout.ZoneSpeed, _loadout.ZoneSize,
                _loadout.CurrentRod.BarPerks);
            _barInput = _config.InputMode == BarInputMode.Tilt
                ? new TiltBarInput(_world.Rod.transform, _config.TiltSensitivity)
                : (IBarInput)new TriggerBarInput(_input, hand);
            _telemetry.Minigame = _minigame;
            _telemetry.BarInput = _barInput;
            _fightSettle = FightSettleTime;
            _nextTug = Time.time;
            _nextReelClick = Time.time;
            // The bar stays put where the bobber landed while the fish drags the bobber around
            _barAnchor.position = _world.Bobber.RestPosition;
            _fightOffset = Vector3.zero;
            _fightTime = _zoneTime = 0f;
            _world.CatchBar.Show(_barAnchor, _config.CatchBarScale, _fish.Trait, _input.SaberColor(Hand.Left), _input.SaberColor(Hand.Right));
            _world.CatchBar.Render(_minigame);
            _world.CatchBar.SetTimer(_config.ShowFightTimer ? 0f : (float?)null);
            Plugin.Log.Info($"Fight started: {_fish}, input {_config.InputMode}, difficulty {_config.Difficulty}.");
            if (_context.CurrentFish != null)
                FishEngaged?.Invoke(_context.CurrentFish);
            _context.SetState(FishingState.Fighting);
        }

        public void Tick(Hand hand)
        {
            ThrashBobber();

            // Let the rod settle after the hook yank before calibrating tilt and starting the clock
            if (_fightSettle > 0f)
            {
                _fightSettle -= Time.deltaTime;
                if (_fightSettle <= 0f)
                    _barInput.Begin();
                _rodLoad.Settle();
                return;
            }

            float control = _barInput.Read();
            _minigame.Tick(Time.deltaTime, control, _barInput.Mode);
            _rodLoad.Fight(control, _minigame.FishAgitation);
            // Dropping the tip gives the fish a little line: it droops toward the bobber
            _world.Line.Slack = _rodLoad.FightSlack(control);
            _fightTime += Time.deltaTime;
            if (_minigame.FishInZone) _zoneTime += Time.deltaTime;
            _world.CatchBar.Render(_minigame);
            // Read live, so toggling the setting mid-fight takes effect
            _world.CatchBar.SetTimer(_config.ShowFightTimer ? _fightTime : (float?)null);

            var bobberPos = _world.Bobber.transform.position;
            _reactions.Hand = hand;
            _reactions.BobberPosition = bobberPos;
            _world.CatchBar.React(_reactions, _minigame);
            if (_minigame.Bonked)
            {
                // A fish bonks off the end of the bar: a lighter version of Chonky's thud
                _sfx.Play(SfxKind.Plop, bobberPos, 0.5f, 0.95f);
            }
            if (_minigame.FishInZone)
            {
                // Reeling in: clicks and steady tugs
                if (Time.time >= _nextReelClick)
                {
                    _nextReelClick = Time.time + 0.09f;
                    _sfx.Play(SfxKind.Click, _world.Rod.transform.position, 0.45f, 1f + _minigame.Progress * 0.3f);
                }
                if (Time.time >= _nextTug)
                {
                    _nextTug = Time.time + 0.3f;
                    _haptics.Play(hand, HapticKind.Tug);
                }
            }
            else if (Time.time >= _nextTug)
            {
                // Fish thrashing free: splashes
                _nextTug = Time.time + 0.35f + (float)_context.Rng.NextDouble() * 0.3f;
                SplashFx.Spawn(_world.Root, bobberPos, 0.3f + 0.3f * _minigame.FishAgitation, ringCount: 1, dropCount: 2);
            }

            if (_minigame.Result != CatchResult.Ongoing && _context.CurrentFish != null) _context.CurrentFish.FightSeconds = _fightTime;
            switch (_minigame.Result)
            {
                case CatchResult.Caught:
                    _world.CatchBar.Hide();
                    LandFish(hand, bobberPos);
                    break;

                case CatchResult.Escaped:
                    _world.CatchBar.Hide();
                    FloatingText.Spawn(_world.Root, bobberPos + Vector3.up * 0.6f, _minigame.EndedBy?.EndTextKey != null ? Loc.Get(_minigame.EndedBy.EndTextKey) : Loc.Get("BF_POP_GOT_AWAY"), FishingPops.Missed);
                    _sfx.Play(SfxKind.Snap, bobberPos);
                    Plugin.Log.Info($"Fish escaped: {_context.CurrentFish}");
                    int escapeXp = XpRules.XpForEscape(_context.CurrentFish?.Local != null);   // before the fish is let go
                    FishEscaped?.Invoke(bobberPos);
                    _angler.Award(escapeXp, Loc.Get("BF_POP_LESSON"), bobberPos + Vector3.up * 0.35f, 1f);
                    ReelRequested?.Invoke();
                    break;
            }
        }

        /// <summary>The fight is won: reel the fish in to show it on the hook.</summary>
        private void LandFish(Hand hand, Vector3 bobberPos)
        {
            ShowCatchPop(bobberPos);
            SplashFx.Spawn(_world.Root, bobberPos, 0.9f);
            _sfx.Play(SfxKind.Jingle, bobberPos);
            _haptics.Play(hand, HapticKind.Hook);
            Plugin.Log.Info($"Fish caught: {_context.CurrentFish}");
            ReelRequested?.Invoke();
            _rodLoad.BeginCatchReel();
            FishLanded?.Invoke();
        }

        /// <summary>
        /// Awards the catch XP and shows everything in one pop: "Caught!" (or "Perfect Catch!") over
        /// "2.4 kg · Chonky · +30 XP" (no XP in Free Play).
        /// </summary>
        private void ShowCatchPop(Vector3 bobberPos)
        {
            bool perfect = _fightTime > 0f && _zoneTime / _fightTime >= XpRules.PerfectZoneShare;
            int xp = XpRules.XpForCatch(_fish.Difficulty, _fish.WeightKg, perfect, FishTraits.XpMultiplier(_fish.Trait),
                _loadout.CurrentRod.PerfectMultiplier, _fish.ZoneScale, _context.CurrentFish?.Local != null);
            var gain = _angler.Award(xp, null, quiet: true);

            var parts = new List<string> { Loc.Kg(_fish.WeightKg) };
            if (_fish.Trait != FishTrait.None) parts.Add(FishingPops.Colored(FishTraits.Name(_fish.Trait), FishTraits.Color(_fish.Trait)));
            if (gain != null) parts.Add(FishingPops.Colored(Loc.Get("BF_POP_XP", ("xp", gain.Amount)), AnglerFeedback.XpColor));
            string text = $"{Loc.Get(perfect ? "BF_POP_PERFECT" : "BF_POP_CAUGHT")}\n<size=55%>{string.Join(" · ", parts)}</size>";
            FloatingText.Spawn(_world.Root, bobberPos + Vector3.up * 0.6f, text, FishingPops.Hooked, 1.3f, CatchPopTime);
        }

        /// <summary>
        /// The hooked fish drags the bobber around: side to side with the fish on the bar, jerking hard while it's
        /// free of the catch zone and calmer while it's held. Good reeling pulls it toward the player.
        /// </summary>
        private void ThrashBobber()
        {
            var bobber = _world.Bobber;
            Vector3 center = bobber.RestPosition;
            Vector3 toPlayer = _input.HeadPosition - center;
            toPlayer.y = 0f;
            toPlayer.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, toPlayer);

            float t = Time.time;
            bool held = _minigame.FishInZone;
            float agitation = _minigame.FishAgitation;
            float struggle = held ? 0.45f : 1f;

            float lateral = ((_minigame.FishPosition - 0.5f) * 1.1f + (Mathf.PerlinNoise(t * 1.3f, 0.3f) - 0.5f) * 0.6f) * struggle;
            float pull = Mathf.Clamp01(_minigame.Progress) * 0.9f;
            Vector3 target = side * lateral + toPlayer * pull;
            if (!held)
            {
                // Short, sharp jerks while the fish is running free
                float jerk = 0.08f + 0.14f * agitation;
                target += new Vector3(Mathf.PerlinNoise(t * 7f, 1.7f) - 0.5f, 0f, Mathf.PerlinNoise(2.9f, t * 7f) - 0.5f) * (jerk * 2f);
            }
            if (!Lake.Contains(center + target))
                target = side * lateral;   // never drag the bobber up onto the shore

            _fightOffset = Vector3.Lerp(_fightOffset, target, Time.deltaTime * (held ? 3f : 6f));
            bobber.FightOffset = _fightOffset;
            bobber.Dip((held ? 0.02f : 0.04f) + 0.03f * agitation);
        }
    }
}
