using System.Collections.Generic;

namespace BeatFisher.Minigame.Perks
{
    /// <summary>The part of the catch bar a perk's look uses. Two perks on one rod can't share one, or they'd fight over it.</summary>
    internal enum BarPart
    {
        None,
        Zone,
        Frame,
    }

    /// <summary>
    /// A rod perk that changes the catch bar fight. To add one: copy the closest perk, add a line to <see cref="BarPerks"/>,
    /// and give it a view in Views/ if it has a look. Its numbers are public fields, set per rod in rods.json, and a rod can
    /// have several perks: their fill rates multiply, their drifts add, and the first to end the fight wins.
    /// Unity-free, like the rest of the fight, so tests and sims can run it. Perks hold no state: rods share them across fights.
    /// </summary>
    internal abstract class BarPerk
    {
        /// <summary>Its name in rods.json.</summary>
#pragma warning disable CS0649 // filled in from JSON
        public string Type;
#pragma warning restore CS0649

        /// <summary>The part of the bar its view uses.</summary>
        public virtual BarPart Part => BarPart.None;

        /// <summary>What it multiplies the meter's fill rate by, given how long the fish has stayed in the zone.</summary>
        public virtual float FillRate(float secondsInZone) => 1f;

        /// <summary>How far it moves the catch zone this tick, given the gap from the zone's center to the fish.</summary>
        public virtual float ZoneDrift(float gapToFish, float dt) => 0f;

        /// <summary>Whether it ends the fight now, given how long the fish has been out of the zone (grace moments aside).</summary>
        public virtual bool EndsFight(float secondsOutOfZone) => false;

        /// <summary>The text key for "the fight ended this way".</summary>
        public virtual string EndTextKey => null;

        /// <summary>How built up its effect is, 0 to 1, for its view.</summary>
        public virtual float Level(float secondsInZone, float secondsOutOfZone) => 0f;

        /// <summary>The numbers a rod's description can show, as {tokens}.</summary>
        public virtual void AddTokens(Dictionary<string, object> tokens)
        {
        }

        /// <summary>A message for each number that makes no sense.</summary>
        public virtual IEnumerable<string> Problems()
        {
            yield break;
        }

        protected static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
