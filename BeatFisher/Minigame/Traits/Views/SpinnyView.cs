using BeatFisher.Minigame.Perks.Views;
using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Minigame.Traits.Views
{
    /// <summary>The whole bar turns round, once every 12 s; a little whirlpool of glints in the pond.</summary>
    internal sealed class SpinnyView : TraitView
    {
        private const float SpinDegreesPerSecond = 360f / 12f;
        private const float OrbitRadius = 0.45f;
        private const float OrbitSpeed = 2.5f;   // radians per second

        public override void LateRender(CatchBarParts parts, float barTime) =>
            parts.Content.localRotation = Quaternion.Euler(0f, 0f, -barTime * SpinDegreesPerSecond);

        public override void Tell(TraitTell tell)
        {
            for (int i = 0; i < TraitTell.GlintCount; i++)
            {
                float angle = (tell.Time - TraitTell.StartDelay) * OrbitSpeed + i * Mathf.PI * 2f / TraitTell.GlintCount;
                float r = OrbitRadius * (0.8f + 0.2f * Mathf.Sin(tell.Time * 1.3f + i));
                var at = tell.Center + new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                tell.Glint(i, at, 0.07f, 0.45f + 0.35f * Mathf.Sin(tell.Time * 4f + i * 1.7f), tell.Color);
            }
        }
    }
}
