using System.Collections.Generic;
using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Minigame.Perks.Views
{
    /// <summary>What perk and trait looks can reach on the catch bar. Everything is back to normal before the views run each frame or fight.</summary>
    internal sealed class CatchBarParts
    {
        public const int FishStars = 3;     // around the fish (Golden's twinkles, Chonky's dizzy stars, Dancer's spark)
        public const int StarCount = FishStars + 2;   // ...plus two over a stunned catch zone
        public const float ShakeTime = 0.3f;

        public MeshRenderer ZoneRenderer;
        public MeshRenderer[] FrameRenderers;
        public MaterialPropertyBlock Block;
        public Color ZoneColor;
        public Color FrameColor;
        /// <summary>The zone is stunned this frame (Chonky's slam), which overrides a perk's look.</summary>
        public bool ZoneStunned;
        /// <summary>How hard the bar should tremble this frame; a view raises it.</summary>
        public float Tremble;

        // For trait looks
        public Transform Content;
        public Transform Fish;
        public Transform FishShape;
        /// <summary>The fish's body and tail.</summary>
        public MeshRenderer[] FishBody;
        /// <summary>Everything that makes up the fish, for hiding it as a whole.</summary>
        public MeshRenderer[] FishRenderers;
        public MeshRenderer Eye;
        public Transform Outline;
        public MeshRenderer[] OutlineRenderers;
        public Material FishNormal;
        /// <summary>The track's own flat water material.</summary>
        public Material WaterMaterial;
        public Color LeftSaber;
        public Color RightSaber;
        public float TrackWidth;
        public float TrackHeight;
        /// <summary>The track's bottom edge.</summary>
        public float Bottom;
        /// <summary>The fish's height on the bar this frame.</summary>
        public float FishY;
        /// <summary>The zone's center on the bar this frame.</summary>
        public float ZoneY;
        /// <summary>How stunned the zone is, 0 to 1.</summary>
        public float Stun;
        /// <summary>Degrees added to the fish's rotation this frame.</summary>
        public float Twirl;
        /// <summary>Seconds left of the bar's shake; a view starts one with <see cref="ShakeTime"/>.</summary>
        public float Shake;

        private MeshRenderer[] _stars;
        private MaterialPropertyBlock _starBlock;

        public void SetStars(MeshRenderer[] stars)
        {
            _stars = stars;
            _starBlock = new MaterialPropertyBlock();
        }

        public void Star(int i, Vector3 localPosition, float size, float alpha, Color color)
        {
            var star = _stars[i];
            star.enabled = alpha > 0.01f;
            if (!star.enabled) return;
            star.transform.localPosition = localPosition;
            star.transform.localScale = Vector3.one * size;
            color.a = Mathf.Clamp01(alpha);
            _starBlock.SetColor(MaterialFactory.TransparentTintId, color);
            star.SetPropertyBlock(_starBlock);
        }

        public void HideStar(int i) => _stars[i].enabled = false;

        public void HideStars()
        {
            foreach (var star in _stars) star.enabled = false;
        }
    }

    /// <summary>How a perk shows on the catch bar. Should only touch the <see cref="BarPart"/> its perk declares.</summary>
    internal abstract class BarPerkView
    {
        /// <param name="level">The perk's <see cref="BarPerk.Level"/>, 0 to 1.</param>
        public abstract void Render(CatchBarParts parts, float level);
    }

    /// <summary>The perk views by perk name. A perk with no special look isn't listed.</summary>
    internal static class BarPerkViews
    {
        private static readonly Dictionary<string, BarPerkView> Views = new Dictionary<string, BarPerkView>
        {
            ["combo"] = new ComboPerkView(),
            ["glass"] = new GlassPerkView(),
        };

        public static BarPerkView For(BarPerk perk) => Views.TryGetValue(perk.Type, out var view) ? view : null;
    }
}
