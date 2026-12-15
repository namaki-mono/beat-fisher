using System;
using System.Collections.Generic;

namespace BeatFisher.Minigame.Traits
{
    /// <summary>Grooves on the spot, shows a combo of notes, hides them, then dashes the combo from memory.</summary>
    internal sealed class DancerFight : TraitFight
    {
        /// <summary>A combo is 2 to this many moves. The bar has a note for each.</summary>
        public const int MaxMoves = 5;

        private enum Phase { Rest, Show, Dance }

        private Phase _phase;
        private float _timer;
        private float _showTime;
        private int _step;
        private float _dashTime = -1f;   // seconds into the current dash, or −1 between dashes
        private float _dashFrom;
        private float _dashTo;
        private readonly List<int> _moves = new List<int>();
        private readonly List<float> _targets = new List<float>();

        /// <summary>The coming combo, in order (+1 up, −1 down); empty while it rests.</summary>
        public IReadOnlyList<int> Combo => _moves;
        /// <summary>True while the combo's notes are on show (they hide just before the dancing starts).</summary>
        public bool Showing => _phase == Phase.Show && _timer > T.DanceHideTime;
        /// <summary>0 when the notes appear, 1 as they vanish.</summary>
        public float ShowProgress => _phase != Phase.Show ? 0f : Clamp(1f - (_timer - T.DanceHideTime) / _showTime, 0f, 1f);
        /// <summary>The direction of the dash done this tick (+1 / −1), or 0.</summary>
        public int Danced { get; private set; }

        public override bool Wanders => false;

        public override void Start() => _timer = RestTime();

        public override void BeginTick() => Danced = 0;

        /// <summary>Rest → show the combo's notes (then hide them) → dash the combo, one move at a time.</summary>
        public override bool BeforeSpring(float dt, float liveliness)
        {
            TickDance(dt, liveliness);
            // Mid-dash it snaps straight to the move's spot (nothing else steers it), then holds there
            if (_dashTime < 0f) return false;
            TickDash(dt, liveliness);
            return true;
        }

        /// <summary>Between combos it grooves on the spot: a swaying two-step, livelier for livelier fish.</summary>
        public override float SpringTarget(float target, float liveliness) => _phase == Phase.Dance ? target
            : target + (0.06f + 0.06f * liveliness) * (float)(Math.Sin(Game.Time * 3.5f) + 0.5 * Math.Sin(Game.Time * 7f));

        private void TickDance(float dt, float d)
        {
            _timer -= dt;
            if (_timer > 0f) return;
            switch (_phase)
            {
                case Phase.Rest:
                    PlanCombo(d);
                    _phase = Phase.Show;
                    _showTime = T.DanceShowBase + T.DanceShowPerNote * _moves.Count;
                    _timer = _showTime + T.DanceHideTime;
                    break;
                case Phase.Show:
                    _phase = Phase.Dance;
                    _step = 0;
                    _timer = 0f;
                    goto case Phase.Dance;
                case Phase.Dance:
                    int dir = _moves[_step];
                    _dashFrom = Game.FishPosition;
                    _dashTo = _targets[_step];
                    _dashTime = 0f;
                    Game.DrainGrace = T.DashGrace;   // a moment to catch up after each dash
                    Danced = dir;
                    if (++_step < _moves.Count)
                    {
                        _timer = T.DashTime + T.DashHold - 0.08f * d;
                    }
                    else
                    {
                        _phase = Phase.Rest;
                        _timer = RestTime();
                        _moves.Clear();
                        _targets.Clear();
                    }
                    break;
            }
        }

        /// <summary>One dash, a quick ease-out snap from where it was to the move's spot; a spot past the end of the bar bonks into it.</summary>
        private void TickDash(float dt, float d)
        {
            _dashTime += dt;
            float u = Math.Min(1f, _dashTime / T.DashTime);
            float eased = 1f - (1f - u) * (1f - u) * (1f - u);
            float before = Game.FishPosition;
            Game.FishPosition = _dashFrom + (_dashTo - _dashFrom) * eased;
            Game.FishVelocity = (Game.FishPosition - before) / dt;
            Game.HitEnds(d);
            if (u >= 1f)
            {
                // Arrived: hold the spot until the next move (or the groove once the combo is done)
                _dashTime = -1f;
                Game.FishTarget = Clamp(Game.FishPosition, 0.03f, 0.97f);
                Game.FishVelocity = 0f;
            }
        }

        /// <summary>
        /// The next combo, 2–5 moves (more for livelier fish), each up or down 0.3–0.5 of the bar. Planned in order
        /// from where the fish is, so the notes shown are the moves danced. A move only turns round when there's under 0.15 of
        /// room its way; otherwise it can run on into the end of the bar and bonk.
        /// </summary>
        private void PlanCombo(float d)
        {
            _moves.Clear();
            _targets.Clear();
            int count = Math.Min(MaxMoves, 2 + Rng.Next(2 + (int)Math.Round(3f * d)));
            float at = Game.FishPosition;
            for (int i = 0; i < count; i++)
            {
                float distance = 0.3f + 0.2f * (float)Rng.NextDouble();
                int dir = Rng.NextDouble() < 0.5 ? 1 : -1;
                float room = dir > 0 ? 0.97f - at : at - 0.03f;
                if (room < 0.15f) dir = -dir;
                float to = at + dir * distance;   // may lie past the end: the dash bonks into it
                _moves.Add(dir);
                _targets.Add(to);
                at = Clamp(to, 0.03f, 0.97f);
            }
        }

        /// <summary>Seconds of rest between combos, 0.8–1.6 s, shorter for livelier fish.</summary>
        private float RestTime() => T.DanceRestBase - T.DanceRestPerDifficulty * Game.Liveliness + (float)Rng.NextDouble() * T.DanceRestSpread;
    }
}
