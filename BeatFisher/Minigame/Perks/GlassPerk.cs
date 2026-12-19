using System;
using System.Collections.Generic;

namespace BeatFisher.Minigame.Perks
{
    /// <summary>The fish out of the zone too long snaps the line.</summary>
    internal sealed class GlassPerk : BarPerk
    {
        /// <summary>Seconds the fish can be out of the zone.</summary>
        public float SnapSeconds = 1.2f;

        public override BarPart Part => BarPart.Frame;

        public override bool EndsFight(float secondsOutOfZone) => secondsOutOfZone >= SnapSeconds;

        public override string EndTextKey => "BF_PERK_GLASS_END";

        public override float Level(float secondsInZone, float secondsOutOfZone) => Math.Min(1f, secondsOutOfZone / SnapSeconds);

        public override void AddTokens(Dictionary<string, object> tokens) => tokens["snapSeconds"] = SnapSeconds;

        public override IEnumerable<string> Problems()
        {
            if (SnapSeconds <= 0f) yield return "glass snapSeconds must be above 0.";
        }
    }
}
