using System.Collections.Generic;

namespace BeatFisher.Minigame.Perks
{
    /// <summary>The meter fills slowly at first, then faster the longer the fish stays in the zone.</summary>
    internal sealed class ComboPerk : BarPerk
    {
        /// <summary>The fill rate as the fish enters the zone...</summary>
        public float StartRate = 0.7f;
        /// <summary>...reaching the normal rate after this many seconds in the zone...</summary>
        public float NormalAfter = 1f;
        /// <summary>...then climbing for this many seconds more...</summary>
        public float Ramp = 2.5f;
        /// <summary>...to this many times the normal rate.</summary>
        public float MaxRate = 2f;

        public override BarPart Part => BarPart.Zone;

        public override float Level(float secondsInZone, float secondsOutOfZone) => Clamp01((secondsInZone - NormalAfter) / Ramp);

        public override float FillRate(float secondsInZone) => secondsInZone < NormalAfter
            ? StartRate + (1f - StartRate) * secondsInZone / NormalAfter
            : 1f + (MaxRate - 1f) * Level(secondsInZone, 0f);

        public override void AddTokens(Dictionary<string, object> tokens) => tokens["maxRate"] = MaxRate;

        public override IEnumerable<string> Problems()
        {
            if (NormalAfter <= 0f) yield return "combo normalAfter must be above 0.";
            if (Ramp <= 0f) yield return "combo ramp must be above 0.";
            if (StartRate <= 0f) yield return "combo startRate must be above 0.";
            if (MaxRate < 1f) yield return "combo maxRate can't be below 1.";
        }
    }
}
