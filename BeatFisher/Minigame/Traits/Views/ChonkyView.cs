using BeatFisher.Feedback;
using BeatFisher.Minigame.Perks.Views;
using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Minigame.Traits.Views
{
    /// <summary>
    /// A fat icon with a slow belly wobble; it crouches away from the end it's about to charge, stretches as it charges, and after
    /// the slam the bar shakes and dizzy stars circle both the fish and the stunned zone. In the pond: slow, wide ripples.
    /// </summary>
    internal sealed class ChonkyView : TraitView
    {
        private static readonly Vector3 Shape = new Vector3(1.35f, 1.6f, 1f);

        private GameObject _belly, _cheek;

        public override void Build(CatchBarParts parts)
        {
            // A round belly and a puffed cheek bulging out of the body
            _belly = MeshUtil.Part(PrimitiveType.Sphere, parts.FishShape, new Vector3(0.004f, -0.018f, -0.002f), Vector3.zero, new Vector3(0.085f, 0.05f, 0.028f), Color.white, "Belly");
            _cheek = MeshUtil.Part(PrimitiveType.Sphere, parts.FishShape, new Vector3(0.03f, -0.012f, -0.008f), Vector3.zero, new Vector3(0.03f, 0.026f, 0.02f), new Color(1f, 0.75f, 0.7f), "Cheek");
            _belly.GetComponent<MeshRenderer>().sharedMaterial = parts.FishNormal;
            _belly.SetActive(false);
            _cheek.SetActive(false);
        }

        public override void Reset(CatchBarParts parts)
        {
            _belly.SetActive(false);
            _cheek.SetActive(false);
        }

        public override void Dress(CatchBarParts parts)
        {
            _belly.SetActive(true);
            _cheek.SetActive(true);
            parts.FishShape.localScale = Shape;
        }

        public override void Render(CatchBarParts parts, CatchMinigame game)
        {
            var fight = (ChonkyFight)game.TraitFight;
            float wobble = Mathf.Sin(Time.time * 4f) * 0.06f;
            var shape = Vector3.Scale(Shape, new Vector3(1f + wobble, 1f - wobble, 1f));
            if (fight.ChargeCue != 0)
            {
                float wind = fight.ChargeCueProgress;
                shape = Vector3.Scale(shape, new Vector3(1f + 0.25f * wind, 1f - 0.35f * wind, 1f));
                parts.Fish.localPosition += Vector3.up * (-fight.ChargeCue * 0.03f * wind);
            }
            else if (fight.Charging)
            {
                shape = Vector3.Scale(shape, new Vector3(0.85f, 1.3f, 1f));
            }
            parts.FishShape.localScale = shape;
            if (fight.Slammed) parts.Shake = CatchBarParts.ShakeTime;

            float dazed = fight.Dazed;
            var starColor = new Color(1f, 0.92f, 0.4f);
            for (int i = 0; i < CatchBarParts.FishStars; i++)
            {
                float angle = Time.time * 5f + i * Mathf.PI * 2f / CatchBarParts.FishStars;
                var at = new Vector3(Mathf.Cos(angle) * 0.075f, parts.FishY + 0.085f + Mathf.Sin(angle) * 0.022f, -0.05f);
                parts.Star(i, at, 0.022f, dazed > 0f ? Mathf.Min(1f, dazed * 3f) : 0f, starColor);
            }
            for (int i = CatchBarParts.FishStars; i < CatchBarParts.StarCount; i++)
            {
                float angle = -Time.time * 4f + i * Mathf.PI;
                var at = new Vector3(Mathf.Cos(angle) * 0.07f, parts.ZoneY + Mathf.Sin(angle) * 0.03f, -0.05f);
                parts.Star(i, at, 0.025f, parts.Stun > 0f ? Mathf.Min(1f, parts.Stun * 3f) : 0f, starColor);
            }
        }

        /// <summary>A heavy thud as it hits the end of the bar, and it's seeing stars.</summary>
        public override void React(TraitReactions reactions, CatchMinigame game)
        {
            if (!((ChonkyFight)game.TraitFight).Slammed) return;
            reactions.Sfx.Play(SfxKind.Plop, reactions.BobberPosition, 0.9f, 0.55f);
            reactions.Haptics.Play(reactions.Hand, HapticKind.Tug);
            SplashFx.Spawn(reactions.WorldRoot, reactions.BobberPosition, 0.6f, ringCount: 2, dropCount: 4);
            reactions.Rod.Jolt(0.4f);
        }

        /// <summary>Something big is down there: slow, wide ripples.</summary>
        public override void Tell(TraitTell tell)
        {
            if (tell.Time < tell.Next) return;
            tell.Next = tell.Time + 1.8f + Random.value * 0.8f;
            var offset = Random.insideUnitCircle * 0.3f;
            SplashFx.Spawn(tell.WorldRoot, tell.Center + new Vector3(offset.x, 0f, offset.y), 1.1f, ringCount: 1, dropCount: 0);
            tell.Bobber.Dip(0.02f);
        }
    }
}
