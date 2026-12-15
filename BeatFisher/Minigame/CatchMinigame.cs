using System;
using System.Collections.Generic;
using BeatFisher.Content;
using BeatFisher.Fish;
using BeatFisher.Minigame.Perks;
using BeatFisher.Minigame.Traits;

namespace BeatFisher.Minigame
{
    internal enum BarControlMode
    {
        /// <summary>Control is 0 or 1: held = accelerate up, released = fall (Stardew trigger feel).</summary>
        Acceleration,
        /// <summary>Control is -1..1 and sets the zone's velocity (rod tilt).</summary>
        Velocity,
    }

    internal enum CatchResult { Ongoing, Caught, Escaped }

    /// <summary>
    /// Stardew-style catch logic, independent of Unity scene objects. Everything lives on a 0..1 track
    /// (0 = bottom): the fish darts around, the player keeps the catch zone over it, and progress fills
    /// while the fish is inside the zone and drains while it isn't. What a fish's trait changes is in
    /// Traits/, and what a rod's perks change is in Perks/.
    /// </summary>
    internal class CatchMinigame
    {
        // The numbers are in balance.json
        private static FightTuning T => Tuning.Current.Fight;

        // Catch zone
        public float ZoneSize { get; }

        private readonly FishProfile _fish;
        private readonly Random _rng;
        private readonly float _durationMultiplier;
        private readonly CatchTuning _tuning;
        private readonly float _zoneSpeed;
        private readonly IReadOnlyList<BarPerk> _perks;
        private float _streak;
        private float _strain;

        private float _zoneVelocity;
        private float _dartCooldown;
        private float _zoneStun;
        private float _zoneStunLength;
        private float _bonkCooldown;

        public float ZonePosition { get; private set; }   // bottom edge of the zone
        public float FishPosition { get; internal set; }
        public float Progress { get; private set; } = Tuning.Current.Fight.StartProgress;
        public bool FishInZone => FishPosition >= ZonePosition && FishPosition <= ZonePosition + ZoneSize;
        /// <summary>How fast the fish is moving, 0..1, for splash/haptic flavor.</summary>
        public float FishAgitation => Math.Min(1f, Math.Abs(FishVelocity) / 1.5f);
        public CatchResult Result { get; private set; } = CatchResult.Ongoing;
        public FishTrait Trait => _fish.Trait;
        /// <summary>What the fish's trait is doing in this fight.</summary>
        public TraitFight TraitFight { get; }
        /// <summary>1 right after the catch zone is stunned, fading to 0 as it frees up.</summary>
        public float ZoneStunned => _zoneStun > 0f ? _zoneStun / _zoneStunLength : 0f;
        /// <summary>True on the tick the fish bonked into the top or bottom.</summary>
        public bool Bonked { get; private set; }
        /// <summary>The rod's fight perks.</summary>
        public IReadOnlyList<BarPerk> Perks => _perks;
        /// <summary>How built up a perk's effect is, 0 to 1, for its view.</summary>
        public float PerkLevel(BarPerk perk) => perk.Level(_streak, _strain);
        /// <summary>The perk that ended the fight (the Glass Rod snapping the line) rather than the meter running out, if any.</summary>
        public BarPerk EndedBy { get; private set; }

        // What a trait can reach
        internal float FishVelocity { get; set; }
        internal float FishTarget { get; set; }
        /// <summary>No drain for this many more seconds.</summary>
        internal float DrainGrace { get; set; }
        /// <summary>Seconds into the fight.</summary>
        internal float Time { get; private set; }
        /// <summary>The fish's difficulty on this catch setting, 0 to 1.</summary>
        internal float Liveliness => Math.Min(1f, _fish.Difficulty * _tuning.FishScale);

        /// <summary>The catch zone hangs where it is, deaf to input, for this many seconds.</summary>
        internal void StunZone(float seconds)
        {
            _zoneStun = seconds;
            _zoneStunLength = seconds;
        }

        /// <summary>What the perks multiply the fill rate by.</summary>
        private float PerkFillRate()
        {
            float rate = 1f;
            foreach (var perk in _perks) rate *= perk.FillRate(_streak);
            return rate;
        }

        /// <param name="zoneSpeed">The rod's handling: above 1 the zone is faster and twitchier, below 1 slower and more forgiving.</param>
        /// <param name="zoneSize">The rod's catch zone, multiplying the difficulty's.</param>
        /// <param name="perks">The rod's fight perks, if it has any.</param>
        public CatchMinigame(FishProfile fish, CatchTuning tuning, float durationMultiplier, Random rng, float zoneSpeed = 1f, float zoneSize = 1f,
            IReadOnlyList<BarPerk> perks = null)
        {
            _fish = fish;
            _perks = perks ?? new BarPerk[0];
            _rng = rng;
            _tuning = tuning;
            _durationMultiplier = Math.Max(0.1f, durationMultiplier);
            _zoneSpeed = Math.Max(0.1f, zoneSpeed);
            ZoneSize = Clamp(tuning.ZoneSize * zoneSize * fish.ZoneScale, T.MinZoneSize, T.MaxZoneSize);
            FishPosition = 0.3f + (float)rng.NextDouble() * 0.4f;
            FishTarget = FishPosition;
            ZonePosition = Clamp01(FishPosition - ZoneSize / 2f, 1f - ZoneSize);

            TraitFight = TraitFights.Create(fish.Trait);
            TraitFight.Attach(this, rng);
            TraitFight.Start();
        }

        public void Tick(float dt, float control, BarControlMode mode)
        {
            Bonked = false;
            TraitFight.BeginTick();
            if (Result != CatchResult.Ongoing || dt <= 0f) return;
            Time += dt;
            _bonkCooldown -= dt;
            _zoneStun -= dt;

            MoveZone(dt, control, mode);
            MoveFish(dt);

            DrainGrace -= dt;
            bool inZone = FishInZone;
            _streak = inZone ? _streak + dt : 0f;
            // A grace moment (a blink, a dash, a stunned zone) doesn't count as out of the zone for perks like Glass
            _strain = inZone ? 0f : DrainGrace > 0f || _zoneStun > 0f ? _strain : _strain + dt;

            float gain = T.GainRate * TraitFight.GainScale * PerkFillRate();
            float loss = DrainGrace > 0f ? 0f : T.LossRate * _tuning.LossScale;
            Progress += (inZone ? gain : -loss) * dt / _durationMultiplier;
            if (Progress >= 1f) { Progress = 1f; Result = CatchResult.Caught; }
            else if (Progress <= 0f) { Progress = 0f; Result = CatchResult.Escaped; }
            else
            {
                foreach (var perk in _perks)
                {
                    if (!perk.EndsFight(_strain)) continue;
                    EndedBy = perk;
                    Result = CatchResult.Escaped;
                    break;
                }
            }
        }

        private void MoveZone(float dt, float control, BarControlMode mode)
        {
            // A stunned zone hangs where it was, deaf to input
            if (_zoneStun > 0f)
            {
                _zoneVelocity = 0f;
                return;
            }

            if (mode == BarControlMode.Acceleration)
            {
                // The fish's own pull isn't part of the rod's handling
                float gravity = T.TriggerGravity * _zoneSpeed + TraitFight.ExtraGravity;
                _zoneVelocity += (control > 0.5f ? T.TriggerAcceleration * _zoneSpeed : -gravity) * dt;
            }
            else
            {
                float sag = T.TiltSag + TraitFight.ExtraSag;
                float target = Clamp(control, -1f, 1f) * T.TiltMaxSpeed * _zoneSpeed - sag;
                _zoneVelocity += (target - _zoneVelocity) * Math.Min(1f, T.TiltResponsiveness * _zoneSpeed * dt);
            }

            float maxSpeed = T.MaxZoneSpeed * _zoneSpeed;
            _zoneVelocity = Clamp(_zoneVelocity, -maxSpeed, maxSpeed);
            ZonePosition += _zoneVelocity * dt;
            // Perks can pull it too, on top of the player's steering (the Magnet Rod, toward the fish)
            foreach (var perk in _perks)
                ZonePosition += perk.ZoneDrift(FishPosition - (ZonePosition + ZoneSize / 2f), dt);

            float top = 1f - ZoneSize;
            if (ZonePosition < 0f)
            {
                ZonePosition = 0f;
                _zoneVelocity = mode == BarControlMode.Acceleration ? -_zoneVelocity * T.BottomBounce : 0f;
            }
            else if (ZonePosition > top)
            {
                ZonePosition = top;
                _zoneVelocity = 0f;
            }
        }

        private void MoveFish(float dt)
        {
            float d = Liveliness;
            if (TraitFight.TakesOverMovement(dt, d)) return;

            // Pick new targets more often, and farther away, the harder the fish
            float retargetChance = (T.RetargetBase + d * T.RetargetPerDifficulty) * dt;
            if (_fish.Motion == FishMotion.Smooth) retargetChance *= T.SmoothRetargetShare;
            if (TraitFight.Wanders && _rng.NextDouble() < retargetChance)
                Retarget(T.ReachBase + T.ReachPerDifficulty * d);

            if (TraitFight.BeforeSpring(dt, d)) return;

            // Darters (and some mixed fish) occasionally burst toward their target
            _dartCooldown -= dt;
            float speedScale = 1f;
            if (TraitFight.Wanders && (_fish.Motion == FishMotion.Dart || (_fish.Motion == FishMotion.Mixed && d > 0.5f)) && _dartCooldown <= 0f && _rng.NextDouble() < d * T.DartChancePerDifficulty * dt)
            {
                _dartCooldown = T.DartCooldown;
                FishVelocity += Math.Sign(FishTarget - FishPosition) * (T.DartBurst + d);
            }
            if (_fish.Motion == FishMotion.Smooth) speedScale = T.SmoothSpeedShare;

            // Spring toward the target, with more stiffness (snappier) for harder fish
            float stiffness = (T.StiffnessBase + T.StiffnessPerDifficulty * d) * speedScale;
            float damping = T.DampingBase + T.DampingPerCalm * (1f - d);
            float target = TraitFight.SpringTarget(FishTarget, d);
            float accel = (target - FishPosition) * stiffness - FishVelocity * damping;
            FishVelocity += accel * dt;
            FishPosition += FishVelocity * dt;
            HitEnds(d);
        }

        /// <summary>Keeps the fish on the bar; hitting an end fast bonks, unless its trait does something else about it.</summary>
        internal void HitEnds(float d)
        {
            float impact = 0f;
            if (FishPosition < 0f) { FishPosition = 0f; impact = Math.Abs(FishVelocity); FishVelocity = Math.Abs(FishVelocity) * 0.3f; }
            if (FishPosition > 1f) { FishPosition = 1f; impact = Math.Abs(FishVelocity); FishVelocity = -Math.Abs(FishVelocity) * 0.3f; }
            if (TraitFight.OnImpact(impact, d)) return;
            if (impact >= T.SlamSpeed && _bonkCooldown <= 0f)
            {
                // A sound, nothing more
                Bonked = true;
                _bonkCooldown = T.BonkCooldown;
            }
        }

        internal void Retarget(float reach)
        {
            float target = FishPosition + ((float)_rng.NextDouble() * 2f - 1f) * reach;
            if (_fish.Motion == FishMotion.Sinker) target -= 0.15f;
            if (_fish.Motion == FishMotion.Floater) target += 0.15f;
            target -= TraitFight.RetargetDrop;
            FishTarget = Clamp01(target, 1f);
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
        private static float Clamp01(float v, float max) => Clamp(v, 0f, max);
    }
}
