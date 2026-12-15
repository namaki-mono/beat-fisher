using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Minigame.Perks.Views
{
    /// <summary>The zone warms to gold, and glows more, as the streak builds.</summary>
    internal sealed class ComboPerkView : BarPerkView
    {
        private static readonly Color Gold = new Color(1f, 0.78f, 0.2f);

        public override void Render(CatchBarParts parts, float level)
        {
            if (parts.ZoneStunned || level <= 0f) return;
            var color = Color.Lerp(parts.ZoneColor, Gold, level);
            color.a = Mathf.Lerp(0.25f, 0.6f, level);   // glow
            parts.Block.SetColor(MaterialFactory.OpaqueColorId, color);
            parts.ZoneRenderer.SetPropertyBlock(parts.Block);
        }
    }
}
