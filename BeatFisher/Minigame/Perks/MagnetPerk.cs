using System;
using System.Collections.Generic;

namespace BeatFisher.Minigame.Perks
{
    /// <summary>The catch zone drifts toward the fish, on top of the player's steering.</summary>
    internal sealed class MagnetPerk : BarPerk
    {
        /// <summary>The share of the gap to the fish the zone closes per second.</summary>
        public float Pull = 1f;

        public override float ZoneDrift(float gapToFish, float dt) => gapToFish * Math.Min(1f, Pull * dt);

        public override void AddTokens(Dictionary<string, object> tokens) => tokens["pull"] = Pull;

        public override IEnumerable<string> Problems()
        {
            if (Pull <= 0f) yield return "magnet pull must be above 0.";
        }
    }
}
