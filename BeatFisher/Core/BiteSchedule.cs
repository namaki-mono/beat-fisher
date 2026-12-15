using System;
using System.Collections.Generic;
using BeatFisher.Content;

namespace BeatFisher.Core
{
    /// <summary>When the fish will nibble (teasers) and finally bite, measured from when waiting starts.</summary>
    internal class BiteSchedule
    {
        public float BiteAt { get; private set; }
        public IReadOnlyList<float> Nibbles => _nibbles;

        private readonly List<float> _nibbles = new List<float>();

        /// <summary>Free Play's instant bite: no nibbles, just long enough for the landing splash to read first.</summary>
        public static BiteSchedule Instant() => new BiteSchedule { BiteAt = 0.6f };

        public static BiteSchedule Create(float waitMultiplier, Random rng)
        {
            var t = Tuning.Current.Bites;
            var schedule = new BiteSchedule
            {
                BiteAt = (t.MinWait + (float)rng.NextDouble() * (t.MaxWait - t.MinWait)) * Math.Max(0.1f, waitMultiplier)
            };

            // Teaser nibbles before the bite, never too close to each other or to the bite itself
            int count = rng.Next(0, t.MaxNibbles + 1);
            float earliest = t.FirstNibbleAfter;
            float latest = schedule.BiteAt - t.LastNibbleBefore;
            for (int i = 0; i < count && latest > earliest; i++)
            {
                float nibble = earliest + (float)rng.NextDouble() * (latest - earliest);
                if (schedule._nibbles.TrueForAll(n => Math.Abs(n - nibble) >= t.NibbleMinSpacing))
                    schedule._nibbles.Add(nibble);
            }
            schedule._nibbles.Sort();
            return schedule;
        }
    }
}
