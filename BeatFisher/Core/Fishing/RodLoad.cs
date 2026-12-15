using BeatFisher.Fish;
using UnityEngine;

namespace BeatFisher.Core.Fishing
{
    /// <summary>
    /// How hard the line pulls on the rod (0..1 of its full bend), purely visual. Each call bends the rod this frame; it springs
    /// back once the calls stop. A fish on gives a light bend; tilting the tip up (or holding the trigger) loads it in proportion,
    /// up to near the max at the tilt limit; tilting down ("dropping the tip" to give the fish line) eases most of the light bend away.
    /// </summary>
    internal class RodLoad
    {
        private const float BiteLoad = 0.12f;          // a fish holding the bobber under
        private const float SettleLoad = 0.3f;         // just hooked
        private const float FightLoadBase = 0.12f;     // a fish on the line...
        private const float FightLoadThrash = 0.08f;   // ...more while it darts...
        private const float FightLoadWeight = 0.06f;   // ...and for a big fish
        private const float FightTipDownEase = 0.75f;  // the share of that light bend tilting fully down takes away
        private const float FightLoadPull = 0.62f;     // tilting fully up adds this
        private const float FightShudder = 0.05f;      // a fast quiver while it thrashes
        private const float FightTipDownSlack = 0.05f; // the line from the tip droops this much while tilted fully down
        private const float HeavyFishKg = 8f;
        private const float ReelLoadBase = 0.25f;      // reeling a landed fish in...
        private const float ReelLoadWeight = 0.15f;
        private const float ReelLoadEase = 0.12f;      // ...easing (per second) toward its hanging weight
        private const float HangLoadBase = 0.12f;      // a landed fish dangling from the tip
        private const float HangLoadWeight = 0.18f;
        private const float HangSway = 0.03f;

        private readonly FishingWorld _world;
        private float _reelLoad;

        public RodLoad(FishingWorld world) => _world = world;

        /// <summary>The fish on the line, whose weight bends the rod (null before the first fight).</summary>
        public FishProfile Fish { get; set; }

        /// <summary>No load this frame, so a jolt reads cleanly.</summary>
        public void Slack() => Pull(0f);

        public void Bite() => Pull(BiteLoad);

        public void Settle() => Pull(SettleLoad);

        /// <param name="control">The bar input this frame: −1 tip fully down … +1 tip fully up (trigger: held is a full pull).</param>
        /// <param name="agitation">How hard the fish is thrashing, 0..1.</param>
        public void Fight(float control, float agitation)
        {
            float up = Mathf.Clamp01(control);
            float down = Mathf.Clamp01(-control);
            float onLine = FightLoadBase + FightLoadThrash * agitation + FightLoadWeight * Mathf.Clamp01(Fish.WeightKg / HeavyFishKg);
            float load = onLine * (1f - FightTipDownEase * down)
                + FightLoadPull * up
                + FightShudder * Mathf.Sin(Time.time * 23f) * agitation;
            Pull(Mathf.Clamp01(load));
        }

        /// <summary>The line's droop for this frame's bar input: dropping the tip gives the fish a little line.</summary>
        public float FightSlack(float control) => FightTipDownSlack * Mathf.Clamp01(-control);

        /// <summary>The bobber is coming back with nothing on it.</summary>
        public void BeginEmptyReel() => _reelLoad = 0f;

        /// <summary>The bobber is coming back with the landed fish on it.</summary>
        public void BeginCatchReel() => _reelLoad = ReelLoadBase + ReelLoadWeight * Mathf.Clamp01(Fish.WeightKg / HeavyFishKg);

        /// <summary>A landed fish keeps the rod bent as it comes in, easing toward its hanging weight.</summary>
        public void TickReel()
        {
            if (_reelLoad <= 0f) return;
            _reelLoad = Mathf.MoveTowards(_reelLoad, HangLoad, ReelLoadEase * Time.deltaTime);
            Pull(_reelLoad);
        }

        /// <summary>The landed fish dangling from the tip weighs it down, swaying a little.</summary>
        public void TickHanging() =>
            _world.Rod.Pull(HangLoad + HangSway * Mathf.Sin(Time.time * 2.2f), _world.Rod.Tip.position + Vector3.down * 3f);

        private float HangLoad => Fish == null ? HangLoadBase : HangLoadBase + HangLoadWeight * Mathf.Clamp01(Fish.WeightKg / HeavyFishKg);

        private void Pull(float tension) => _world.Rod.Pull(tension, _world.Bobber.transform.position);
    }
}
