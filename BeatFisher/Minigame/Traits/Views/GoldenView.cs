using BeatFisher.Fish;
using BeatFisher.Minigame.Perks.Views;
using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Minigame.Traits.Views
{
    /// <summary>A glowing gold fish with a dark outline, so the gold reads against the green zone and the yellow meter, and sparkles around it.</summary>
    internal sealed class GoldenView : TraitView
    {
        private Material _gold;

        public override void Build(CatchBarParts parts) => _gold = MaterialFactory.Glowing(FishTraits.Color(FishTrait.Golden), 0.35f);

        public override void Dress(CatchBarParts parts)
        {
            foreach (var r in parts.FishBody) r.sharedMaterial = _gold;
            parts.Outline.gameObject.SetActive(true);
        }

        /// <summary>Sparkles twinkling around the fish.</summary>
        public override void Render(CatchBarParts parts, CatchMinigame game)
        {
            for (int i = 0; i < CatchBarParts.FishStars; i++)
            {
                float phase = Time.time * 1.7f + i * 0.33f;
                float t = phase - Mathf.Floor(phase);
                float angle = (Mathf.Floor(phase) * 2.4f + i * 2.1f) % (Mathf.PI * 2f);
                var at = new Vector3(Mathf.Cos(angle) * 0.085f, parts.FishY + Mathf.Sin(angle) * 0.055f, -0.05f);
                parts.Star(i, at, 0.02f, Mathf.Sin(t * Mathf.PI), new Color(1f, 0.95f, 0.6f));
            }
        }

        /// <summary>One fat gold glint pulsing beside the bobber.</summary>
        public override void Tell(TraitTell tell)
        {
            float pulse = Mathf.Pow(Mathf.Abs(Mathf.Sin(tell.Time * 2.4f)), 3f);
            tell.Glint(0, tell.Center + new Vector3(0.2f, 0f, 0.15f), 0.12f + 0.08f * pulse, 0.35f + 0.6f * pulse, tell.Color);
            for (int i = 1; i < TraitTell.GlintCount; i++) tell.HideGlint(i);
        }
    }
}
