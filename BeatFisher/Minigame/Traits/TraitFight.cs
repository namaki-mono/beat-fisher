using System;
using BeatFisher.Content;

namespace BeatFisher.Minigame.Traits
{
    /// <summary>
    /// What a fish's trait does to the catch bar fight. To add a trait with its own fight: copy the closest file here, add a
    /// line to <see cref="TraitFights"/>, and give it a look in Views/. One instance per fight, so it can hold timers and combos.
    /// This base class is the plain fight, which Golden and Spinny use too: their traits change only the look.
    /// Unity-free, like the rest of the fight, so tests and sims can run it.
    /// </summary>
    internal class TraitFight
    {
        protected static FightTuning T => Tuning.Current.Fight;

        protected CatchMinigame Game { get; private set; }
        protected Random Rng { get; private set; }

        internal void Attach(CatchMinigame game, Random rng)
        {
            Game = game;
            Rng = rng;
        }

        /// <summary>Sets its timers as the fight begins.</summary>
        public virtual void Start()
        {
        }

        /// <summary>Clears what only lasts one tick (a blink, a dash, a slam).</summary>
        public virtual void BeginTick()
        {
        }

        /// <summary>Multiplies the meter's fill rate.</summary>
        public virtual float GainScale => 1f;

        /// <summary>Extra fall on trigger; not part of the rod's handling.</summary>
        public virtual float ExtraGravity => 0f;

        /// <summary>Extra pull down on tilt.</summary>
        public virtual float ExtraSag => 0f;

        /// <summary>How far below a new target it aims.</summary>
        public virtual float RetargetDrop => 0f;

        /// <summary>Whether it picks new targets and darts about on its own.</summary>
        public virtual bool Wanders => true;

        /// <summary>Moves the fish itself instead of the usual movement this tick, if it wants to. True if it did.</summary>
        public virtual bool TakesOverMovement(float dt, float liveliness) => false;

        /// <summary>Runs after the fish may have picked a new target. True to skip the spring toward the target this tick.</summary>
        public virtual bool BeforeSpring(float dt, float liveliness) => false;

        /// <summary>Where the spring pulls the fish, given its target.</summary>
        public virtual float SpringTarget(float target, float liveliness) => target;

        /// <summary>The fish hit an end of the bar this hard. True if that did something, which stops the usual bonk.</summary>
        public virtual bool OnImpact(float impact, float liveliness) => false;

        protected static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}
