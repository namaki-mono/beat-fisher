using System;

namespace BeatFisher.Minigame.Traits
{
    /// <summary>Blinks to a new spot on the bar, showing where first, and now and then blinks again straight away.</summary>
    internal sealed class TeleportingFight : TraitFight
    {
        private float _blinkTimer;
        private bool _chainBlink;

        /// <summary>0 normally, rising to 1 just before the fish blinks.</summary>
        public float BlinkWarning => _blinkTimer < T.BlinkWarnTime ? 1f - _blinkTimer / T.BlinkWarnTime : 0f;
        /// <summary>True on the tick it blinked.</summary>
        public bool Blinked { get; private set; }
        /// <summary>Where the fish reappears, valid while <see cref="BlinkWarning"/> is above 0.</summary>
        public float BlinkTarget { get; private set; }

        public override void Start() => _blinkTimer = BlinkDelay();

        public override void BeginTick() => Blinked = false;

        public override bool BeforeSpring(float dt, float liveliness)
        {
            bool warned = _blinkTimer < T.BlinkWarnTime;
            _blinkTimer -= dt;
            // The landing spot is picked (and shown) when the warning starts, so a sharp player can get there first
            if (!warned && _blinkTimer < T.BlinkWarnTime)
                BlinkTarget = PickBlinkTarget();
            if (_blinkTimer <= 0f)
            {
                // Now and then it blinks again straight away (never three in a row)
                _chainBlink = !_chainBlink && Rng.NextDouble() < T.ChainBlinkChance;
                _blinkTimer = _chainBlink ? T.ChainBlinkDelay : BlinkDelay();
                Game.FishPosition = Game.FishTarget = BlinkTarget;
                Game.FishVelocity = 0f;
                Game.DrainGrace = T.BlinkGrace;
                Blinked = true;
            }
            return false;
        }

        /// <summary>Where the fish will reappear, well away from where it is now.</summary>
        private float PickBlinkTarget()
        {
            float from = Game.FishPosition;
            float to = from;
            for (int attempt = 0; attempt < 10 && Math.Abs(to - from) < T.BlinkMinJump; attempt++)
                to = 0.05f + (float)Rng.NextDouble() * 0.9f;
            if (Math.Abs(to - from) < T.BlinkMinJump)
                to = from > 0.5f ? from - T.BlinkMinJump : from + T.BlinkMinJump;
            return to;
        }

        /// <summary>Seconds to the next blink: 1.5–3 s, sooner for livelier fish.</summary>
        private float BlinkDelay() => T.BlinkDelayBase - T.BlinkDelayPerDifficulty * Game.Liveliness + (float)Rng.NextDouble() * T.BlinkDelaySpread;
    }
}
