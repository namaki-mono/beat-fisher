using System.Collections.Generic;
using System.Linq;
using BeatFisher.BeatSaver;

namespace BeatFisher.Fish.BaitChoices
{
    /// <summary>
    /// An extra choice the player makes for a bait, with its own row on the tackle box, and how it filters the pond.
    /// To add one, implement this and add a line to <see cref="BaitChoiceList"/>; a bait then names it in baits.json.
    /// </summary>
    internal interface IBaitChoice
    {
        /// <summary>Its name in baits.json.</summary>
        string Name { get; }
        IReadOnlyList<(string value, string label)> Options { get; }
        string DefaultValue { get; }
        void ApplyTo(PondQuery query, string value);
        /// <summary>How a value reads, or null if it isn't one of the options.</summary>
        string Label(string value);
    }

    internal static class BaitChoiceList
    {
        private static readonly IBaitChoice[] All = { new GenreChoice() };

        public static IEnumerable<string> Names => All.Select(c => c.Name);

        public static IBaitChoice Find(string name) => All.FirstOrDefault(c => c.Name == name);
    }
}
