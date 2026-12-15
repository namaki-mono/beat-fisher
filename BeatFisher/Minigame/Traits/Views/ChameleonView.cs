using BeatFisher.Minigame.Perks.Views;
using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Minigame.Traits.Views
{
    /// <summary>
    /// Water-colored all over, eye included, so it only shows against the catch zone. Every so often a faint outline flickers,
    /// so a lost fish can be found by watching closely. In the pond: glints drifting between leaf green and water blue.
    /// </summary>
    internal sealed class ChameleonView : TraitView
    {
        private const float ShimmerPeriod = 2.4f;
        private const float ShimmerTime = 0.3f;
        private static readonly Color Shimmer = new Color(0.35f, 0.55f, 0.8f);

        private MaterialPropertyBlock _shimmerBlock;

        public override void Build(CatchBarParts parts) => _shimmerBlock = new MaterialPropertyBlock();

        public override void Dress(CatchBarParts parts)
        {
            foreach (var r in parts.FishBody) r.sharedMaterial = parts.WaterMaterial;
            parts.Eye.sharedMaterial = parts.WaterMaterial;
            parts.Outline.gameObject.SetActive(true);
            foreach (var r in parts.OutlineRenderers) r.sharedMaterial = MaterialFactory.Transparent();
        }

        public override void Render(CatchBarParts parts, CatchMinigame game)
        {
            float phase = Time.time % ShimmerPeriod;
            float alpha = phase < ShimmerTime ? 0.3f * Mathf.Sin(phase / ShimmerTime * Mathf.PI) : 0f;
            var tint = Shimmer;
            tint.a = alpha;
            _shimmerBlock.SetColor(MaterialFactory.TransparentTintId, tint);
            foreach (var r in parts.OutlineRenderers)
            {
                r.enabled = alpha > 0.01f;
                r.SetPropertyBlock(_shimmerBlock);
            }
        }

        /// <summary>Camouflage: glints drifting around the bobber, slowly shifting between leaf green and water blue.</summary>
        public override void Tell(TraitTell tell)
        {
            for (int i = 0; i < TraitTell.GlintCount; i++)
            {
                float angle = (tell.Time - TraitTell.StartDelay) * 0.4f + i * Mathf.PI * 2f / TraitTell.GlintCount;
                float r = 0.3f + 0.1f * Mathf.Sin(tell.Time * 0.7f + i * 2f);
                var at = tell.Center + new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                var shade = Color.Lerp(tell.Color, new Color(0.2f, 0.4f, 0.65f), 0.5f + 0.5f * Mathf.Sin(tell.Time * 0.9f + i * 1.3f));
                tell.Glint(i, at, 0.08f, 0.2f + 0.3f * Mathf.Max(0f, Mathf.Sin(tell.Time * 1.1f + i * 2.4f)), shade);
            }
        }
    }
}
