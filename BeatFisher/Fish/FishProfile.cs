namespace BeatFisher.Fish
{
    /// <summary>How a fish moves in the catch minigame (Stardew-style motion types).</summary>
    internal enum FishMotion
    {
        Mixed,    // a bit of everything
        Smooth,   // gentle, flowing moves
        Dart,     // sudden quick bursts
        Sinker,   // prefers the bottom
        Floater,  // prefers the top
    }

    /// <summary>A fun quirk a fish can roll: it changes the fight, shows in the pond while circling and pays extra XP.</summary>
    internal enum FishTrait
    {
        None,
        Teleporting,  // blinks to a new spot on the catch bar
        Dancer,       // shows a combo of note arrows, then dashes it from memory
        Chonky,       // heavy: drags the catch zone down, charges the ends of the bar, weighs more
        Golden,       // no change, just shiny and worth double
        Spinny,       // the catch bar spins
        Chameleon,    // water-colored: only shows over the catch zone
    }

    /// <summary>Everything the minigame needs to know about a fish.</summary>
    internal class FishProfile
    {
        /// <summary>0 = lazy, 1 = frantic.</summary>
        public float Difficulty { get; set; }
        public FishMotion Motion { get; set; }
        public float WeightKg { get; set; }
        public FishTrait Trait { get; set; }
        /// <summary>Rolled a giant's weight (<see cref="FishWeight.RollVariation"/>).</summary>
        public bool Giant { get; set; }
        /// <summary>Multiplies the catch zone (from the map's NJS: below 1 for fast maps, above 1 for slow ones).</summary>
        public float ZoneScale { get; set; } = 1f;

        public override string ToString() =>
            $"{(Trait == FishTrait.None ? "" : Trait + " ")}{Motion} fish, difficulty {Difficulty:F2}, {WeightKg:F1} kg, zone ×{ZoneScale:F2}";
    }
}
