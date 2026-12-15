using BeatFisher.Fish;
using BeatFisher.Feedback;
using BeatFisher.Minigame.Perks.Views;
using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Minigame.Traits.Views
{
    /// <summary>The fish flickers faster and faster while a ghost fades in where it will reappear; sparkles blink in the pond.</summary>
    internal sealed class TeleportingView : TraitView
    {
        private Transform _ghost;
        private MeshRenderer[] _ghostRenderers;
        private MaterialPropertyBlock _ghostBlock;

        public override void Build(CatchBarParts parts)
        {
            // A see-through ghost where the fish is about to reappear
            _ghost = new GameObject("BlinkGhost").transform;
            _ghost.SetParent(parts.Content, false);
            var transparent = MaterialFactory.Transparent();
            _ghostRenderers = new[]
            {
                MeshUtil.Part(PrimitiveType.Sphere, _ghost, Vector3.zero, Vector3.zero, new Vector3(0.11f, 0.065f, 0.03f), Color.white, "Body").GetComponent<MeshRenderer>(),
                MeshUtil.Part(PrimitiveType.Cube, _ghost, new Vector3(-0.065f, 0f, 0f), new Vector3(0f, 0f, 45f), new Vector3(0.04f, 0.04f, 0.02f), Color.white, "Tail").GetComponent<MeshRenderer>(),
            };
            foreach (var r in _ghostRenderers) r.sharedMaterial = transparent;
            _ghostBlock = new MaterialPropertyBlock();
            _ghost.gameObject.SetActive(false);
        }

        public override void Reset(CatchBarParts parts) => _ghost.gameObject.SetActive(false);

        public override void Render(CatchBarParts parts, CatchMinigame game)
        {
            var fight = (TeleportingFight)game.TraitFight;
            float warning = fight.BlinkWarning;
            bool visible = warning <= 0f || Mathf.Sin(Time.time * (25f + 45f * warning)) > -0.3f;
            foreach (var r in parts.FishRenderers) r.enabled = visible;
            _ghost.gameObject.SetActive(warning > 0f);
            if (warning > 0f)
            {
                float ghostY = parts.Bottom + Mathf.Clamp(fight.BlinkTarget * parts.TrackHeight, 0.04f, parts.TrackHeight - 0.04f);
                _ghost.localPosition = new Vector3(0f, ghostY, -0.03f);
                var tint = FishTraits.Color(FishTrait.Teleporting);
                tint.a = 0.25f + 0.5f * warning;
                _ghostBlock.SetColor(MaterialFactory.TransparentTintId, tint);
                foreach (var r in _ghostRenderers) r.SetPropertyBlock(_ghostBlock);
            }
        }

        public override void React(TraitReactions reactions, CatchMinigame game)
        {
            if (!((TeleportingFight)game.TraitFight).Blinked) return;
            reactions.Rod.Jolt(0.2f);
            reactions.Sfx.Play(SfxKind.Plip, reactions.BobberPosition, 0.6f, 1.9f);
            SplashFx.Spawn(reactions.WorldRoot, reactions.BobberPosition, 0.4f, ringCount: 1, dropCount: 3);
        }

        /// <summary>Sparkles blinking in and out around the bobber.</summary>
        public override void Tell(TraitTell tell)
        {
            if (tell.Time >= tell.Next)
            {
                tell.Next = tell.Time + 0.3f + Random.value * 0.3f;
                int i = tell.Oldest();
                float angle = Random.value * Mathf.PI * 2f;
                float r = 0.25f + Random.value * 0.45f;
                tell.Offset[i] = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                tell.Age[i] = 0f;
            }
            for (int i = 0; i < TraitTell.GlintCount; i++)
            {
                tell.Age[i] += Time.deltaTime;
                float t = tell.Age[i] / TraitTell.PopLife;
                tell.Glint(i, tell.Center + tell.Offset[i], 0.09f, t < 1f ? Mathf.Sin(t * Mathf.PI) : 0f, Color.Lerp(tell.Color, Color.white, 0.4f));
            }
        }
    }
}
