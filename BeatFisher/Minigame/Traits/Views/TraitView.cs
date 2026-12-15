using BeatFisher.Feedback;
using BeatFisher.Input;
using BeatFisher.Minigame.Perks.Views;
using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Minigame.Traits.Views
{
    /// <summary>What a trait's fight sets off in the world beyond the bar this tick: sounds, jolts, splashes.</summary>
    internal sealed class TraitReactions
    {
        public Sfx Sfx;
        public Haptics Haptics;
        public Rod Rod;
        public Transform WorldRoot;
        public Hand Hand;
        public Vector3 BobberPosition;
    }

    /// <summary>
    /// Everything about a trait the player sees and hears: its look on the catch bar, its reactions during the fight, and its
    /// hint in the pond while the fish circles the bobber. To add a trait: copy the closest file here and add a line to
    /// <see cref="TraitViews"/>. This base class shows nothing, which suits a plain fish.
    /// </summary>
    internal class TraitView
    {
        /// <summary>Builds the bar parts only this trait uses, once, when the bar is built.</summary>
        public virtual void Build(CatchBarParts parts)
        {
        }

        /// <summary>A new fight on the bar: hide and reset this trait's own parts (it may not be this fish's trait).</summary>
        public virtual void Reset(CatchBarParts parts)
        {
        }

        /// <summary>This fish has the trait: dress the bar for it as it appears.</summary>
        public virtual void Dress(CatchBarParts parts)
        {
        }

        /// <summary>The trait's look this frame, after the fish is placed on the bar.</summary>
        public virtual void Render(CatchBarParts parts, CatchMinigame game)
        {
        }

        /// <summary>The trait's look after the bar has been placed in the world this frame.</summary>
        /// <param name="barTime">Seconds since the bar appeared.</param>
        public virtual void LateRender(CatchBarParts parts, float barTime)
        {
        }

        /// <summary>Sounds, jolts and splashes for what the fight did this tick.</summary>
        public virtual void React(TraitReactions reactions, CatchMinigame game)
        {
        }

        /// <summary>The hint in the water this frame, while the fish circles the bobber.</summary>
        public virtual void Tell(TraitTell tell)
        {
        }
    }
}
