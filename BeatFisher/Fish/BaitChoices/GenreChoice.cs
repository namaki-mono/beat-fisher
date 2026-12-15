using System.Collections.Generic;
using System.Linq;
using BeatFisher.BeatSaver;

namespace BeatFisher.Fish.BaitChoices
{
    /// <summary>The Genre Lure's choice: which genre tag it fishes for.</summary>
    internal sealed class GenreChoice : IBaitChoice
    {
        public string Name => "genre";

        public IReadOnlyList<(string value, string label)> Options => Species.Genres.Select(g => (g.Tag, g.Name)).ToList();

        public string DefaultValue => Bait.DefaultGenre;

        public void ApplyTo(PondQuery query, string value) => query.AddTags(value);

        public string Label(string value) => Species.Genres.FirstOrDefault(g => g.Tag == value)?.Name;
    }
}
