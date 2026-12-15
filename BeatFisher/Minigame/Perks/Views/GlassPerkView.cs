using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Minigame.Perks.Views
{
    /// <summary>The frame reddens and the bar trembles, harder as the line nears snapping.</summary>
    internal sealed class GlassPerkView : BarPerkView
    {
        private static readonly Color Strained = new Color(1f, 0.2f, 0.15f);
        private const float MaxTremble = 0.02f;

        public override void Render(CatchBarParts parts, float level)
        {
            if (level <= 0f) return;
            var color = Color.Lerp(parts.FrameColor, Strained, level);
            color.a = 0.4f * level;
            foreach (var renderer in parts.FrameRenderers)
            {
                parts.Block.SetColor(MaterialFactory.OpaqueColorId, color);
                renderer.SetPropertyBlock(parts.Block);
            }
            parts.Tremble = Mathf.Max(parts.Tremble, MaxTremble * level * level);
        }
    }
}
