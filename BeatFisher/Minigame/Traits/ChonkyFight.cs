using System;

namespace BeatFisher.Minigame.Traits
{
    /// <summary>Heavy: drags the catch zone down, reels in slower, and charges the ends of the bar, stunning itself and the zone.</summary>
    internal sealed class ChonkyFight : TraitFight
    {
        private float _chargeTimer;
        private bool _charging;
        private float _daze;

        /// <summary>The end it is about to charge (+1 top, −1 bottom) while winding up, else 0.</summary>
        public int ChargeCue { get; private set; }
        /// <summary>0 as the windup starts, 1 as it charges.</summary>
        public float ChargeCueProgress => ChargeCue == 0 ? 0f : Clamp(1f - _chargeTimer / T.ChargeWindup, 0f, 1f);
        /// <summary>True while it is charging an end of the bar.</summary>
        public bool Charging => _charging;
        /// <summary>1 right after a slam, fading to 0 as the fish comes round.</summary>
        public float Dazed => _daze > 0f ? _daze / T.DazeTime : 0f;
        /// <summary>True on the tick it slammed into the top or bottom.</summary>
        public bool Slammed { get; private set; }

        public override float GainScale => T.ChonkyGain;
        public override float ExtraGravity => T.ChonkyGravity;
        public override float ExtraSag => T.ChonkySag;
        public override float RetargetDrop => 0.1f;

        public override void Start() => _chargeTimer = ChargeDelay();

        public override void BeginTick() => Slammed = false;

        public override bool TakesOverMovement(float dt, float liveliness)
        {
            // Dazed after slamming into the end of the bar, it just sits there
            if (_daze > 0f)
            {
                _daze -= dt;
                Game.FishVelocity = 0f;
                return true;
            }

            // Winds up, then charges straight at an end of the bar (nothing else steers it until it hits)
            if (!TickCharge(dt)) return false;
            Game.FishPosition += Game.FishVelocity * dt;
            Game.HitEnds(liveliness);
            return true;
        }

        public override bool OnImpact(float impact, float liveliness)
        {
            if (impact < T.SlamSpeed) return false;
            Slammed = true;
            _charging = false;
            _chargeTimer = ChargeDelay();
            _daze = T.DazeTime;
            Game.StunZone(T.DazeTime);
            Game.DrainGrace = T.DazeTime;
            Game.FishVelocity = 0f;
            // When it comes round it heads back toward the middle
            Game.Retarget(T.ReachBase + T.ReachPerDifficulty * liveliness);
            Game.FishTarget = Game.FishPosition < 0.5f ? Math.Max(Game.FishTarget, 0.25f) : Math.Min(Game.FishTarget, 0.75f);
            return true;
        }

        /// <summary>Counts down to a charge, winds up, then charges. True while charging (it steers itself).</summary>
        private bool TickCharge(float dt)
        {
            if (_charging) return true;
            bool winding = ChargeCue != 0;
            _chargeTimer -= dt;
            if (!winding && _chargeTimer < T.ChargeWindup)
            {
                // Usually the nearer end, sometimes either
                int nearer = Game.FishPosition >= 0.5f ? 1 : -1;
                ChargeCue = Rng.NextDouble() < 0.3 ? (Rng.NextDouble() < 0.5 ? 1 : -1) : nearer;
            }
            if (_chargeTimer > 0f) return false;
            _charging = true;
            Game.FishVelocity = ChargeCue * T.ChargeSpeed;
            ChargeCue = 0;
            return true;
        }

        /// <summary>Seconds between charges, 2.5–4 s.</summary>
        private float ChargeDelay() => T.ChargeDelayMin + T.ChargeDelaySpread * (float)Rng.NextDouble();
    }
}
