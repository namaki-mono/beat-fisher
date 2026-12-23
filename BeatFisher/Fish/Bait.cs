using System;
using System.Collections.Generic;
using System.Linq;
using BeatFisher.BeatSaver;
using BeatFisher.Content;
using BeatFisher.Fish.BaitChoices;
using UnityEngine;

namespace BeatFisher.Fish
{
    /// <summary>
    /// A bait biases which maps bite, from Content/baits.json: it adds BeatSaver search filters to the pond query and can reject
    /// candidates the API can't filter precisely. Baits only add filters: they never loosen the pond's rating and upvote floors,
    /// so a niche bait just finds fewer maps.
    /// One with the source "owned" catches installed maps instead. What unlocks it is in ladder.json; its words are in strings.csv as BF_BAIT_(ID)_NAME and _DESC.
    /// </summary>
    internal sealed class Bait : IUnlockable
    {
        public string Id { get; }
        public string Name => Loc.Get(NameKey);
        public string Description => Loc.Get(DescriptionKey);
        public string NameKey => $"BF_BAIT_{Id.ToUpperInvariant()}_NAME";
        public string DescriptionKey => $"BF_BAIT_{Id.ToUpperInvariant()}_DESC";
        public Color Color { get; }
        /// <summary>No longer offered, kept so old catches still read right.</summary>
        public bool Retired { get; }
        public IReadOnlyList<string> Aliases { get; }
        /// <summary>The BSIPA plugin id needed to play its maps (null for none), and that mod's display name.</summary>
        public string RequiredMod { get; }
        public string RequiredModName { get; }
        /// <summary>An extra choice the player makes for this bait (the Genre Lure's genre), or null.</summary>
        public IBaitChoice Choice { get; }

        public string UnlockId => "bait:" + Id;
        public UnlockKind Kind => UnlockKind.Bait;
        public string UnlockName => Name;
        public Color Swatch => Color;
        public Unlock Unlock => Unlockables.Of(UnlockId);
        /// <summary>The angler level that unlocks it in Career (0 if a milestone does).</summary>
        public int Level => Unlock.Level;

        /// <summary>It catches the custom maps already installed instead of asking BeatSaver.</summary>
        public bool FromOwnedMaps { get; }

        private readonly BaitFilter _filter;

        private const string OwnedSource = "owned";

        private Bait(BaitData data, IBaitChoice choice)
        {
            Id = data.Id;
            Color = ContentColor.Parse(data.Color);
            Retired = data.Retired;
            Aliases = data.Aliases ?? new List<string>();
            RequiredMod = data.Requires?.Plugin;
            RequiredModName = data.Requires?.Name;
            Choice = choice;
            FromOwnedMaps = data.Source == OwnedSource;
            _filter = data.Filter ?? new BaitFilter();
        }

        /// <param name="choiceValue">The player's <see cref="Choice"/> value, for a bait that has one.</param>
        public void Apply(PondQuery query, string choiceValue = null)
        {
            _filter.ApplyTo(query);
            Choice?.ApplyTo(query, choiceValue ?? Choice.DefaultValue);
        }

        public bool Accepts(MapDetail map) => _filter.Accepts(map);

        public static IReadOnlyList<Bait> All => ContentDb.Current.Baits;

        /// <summary>The genre the genre lure starts on: the most common one.</summary>
        public const string DefaultGenre = "electronic";

        /// <summary>A saved bait id, including retired baits and old ids; the first bait if it's unknown.</summary>
        public static Bait Find(string id) => ContentDb.Current.FindBait(id) ?? All[0];

        /// <summary>How a catch's bait reads: "Tech Lure", "Genre Lure (Dubstep)".</summary>
        public static string Label(string id, string choiceValue = null)
        {
            var bait = Find(id);
            string choice = bait.Choice?.Label(choiceValue);
            return choice != null ? Loc.Get("BF_BAIT_WITH_CHOICE", ("bait", bait.Name), ("choice", choice)) : bait.Name;
        }

        /// <summary>Builds a bait from its baits.json entry, or null with the errors added.</summary>
        internal static Bait Create(BaitData data, List<string> errors)
        {
            int before = errors.Count;
            void Problem(string message) => errors.Add($"baits.json: bait \"{data.Id ?? "(no id)"}\": {message}");

            if (!ContentId.IsValid(data.Id)) Problem("its id must be lowercase letters, numbers, _ or - (a pack:item prefix is reserved).");
            if (!ContentColor.IsValid(data.Color)) Problem($"\"{data.Color}\" isn't a color like #FF9940.");
            if (data.Requires != null && (string.IsNullOrEmpty(data.Requires.Plugin) || string.IsNullOrEmpty(data.Requires.Name)))
                Problem("requires needs both plugin and name.");
            IBaitChoice choice = null;
            if (data.Choice != null)
            {
                choice = BaitChoiceList.Find(data.Choice);
                if (choice == null) Problem($"there's no choice \"{data.Choice}\" (there are: {string.Join(", ", BaitChoiceList.Names)}).");
            }
            if (data.Source != null && data.Source != OwnedSource) Problem($"there's no source \"{data.Source}\" (there is: {OwnedSource}).");
            if (data.Source == OwnedSource && (data.Filter != null || data.Choice != null))
                Problem("a bait for owned maps can't have a filter or a choice, which only BeatSaver understands.");
            foreach (string problem in (data.Filter ?? new BaitFilter()).Problems()) Problem(problem);
            return errors.Count == before ? new Bait(data, choice) : null;
        }
    }

#pragma warning disable CS0649 // filled in from JSON
    internal sealed class BaitData
    {
        public string Id;
        public string Color;
        public bool Retired;
        public List<string> Aliases;
        public ModRequirement Requires;
        public BaitFilter Filter;
        public string Choice;
        /// <summary>Where its maps come from: null for BeatSaver, "owned" for the installed ones.</summary>
        public string Source;
    }

    internal sealed class ModRequirement
    {
        public string Plugin, Name;
    }

    /// <summary>What a bait asks for. Everything is optional; a new filter is a new field here, and in <see cref="PondQuery"/> if BeatSaver takes it.</summary>
    internal sealed class BaitFilter
    {
        public bool Curated, FullSpread, Chroma, Noodle, Vivify;
        /// <summary>All, Ranked, BeatLeader or ScoreSaber.</summary>
        public string Leaderboard;
        /// <summary>BeatSaver tag query: ',' = and, '|' = or, '!' prefix = exclude.</summary>
        public string Tags;
        /// <summary>BeatSaver's filters: at least one difficulty at or above / at or below this NPS.</summary>
        public float? MinNps, MaxNps;
        public int? MinSeconds, MaxSeconds;
        public int? UploadedWithinMonths;
        public DateTime? UploadedBefore;
        // BeatSaver's search matches single difficulties, so these also check the map's hardest one
        public float? HardestNpsAtMost, HardestNpsAbove, HardestNpsBelow;

        public void ApplyTo(PondQuery q)
        {
            q.Curated |= Curated;
            q.FullSpread |= FullSpread;
            q.Chroma |= Chroma;
            q.Noodle |= Noodle;
            q.Vivify |= Vivify;
            if (Leaderboard != null) q.Leaderboard = Leaderboard;
            if (Tags != null) q.Tags = Tags;
            if (MinNps != null) q.MinNps = MinNps;
            if (MaxNps != null) q.MaxNps = MaxNps;
            if (MinSeconds != null) q.MinDuration = MinSeconds;
            if (MaxSeconds != null) q.MaxDuration = MaxSeconds;
            if (UploadedWithinMonths != null) q.From = DateTime.UtcNow.AddMonths(-UploadedWithinMonths.Value);
            if (UploadedBefore != null) q.To = DateTime.SpecifyKind(UploadedBefore.Value, DateTimeKind.Utc);
        }

        public bool Accepts(MapDetail map)
        {
            if (HardestNpsAtMost == null && HardestNpsAbove == null && HardestNpsBelow == null) return true;
            var diffs = map.PublishedVersion?.Diffs;
            float hardest = diffs == null || diffs.Count == 0 ? 0f : diffs.Max(d => d.Nps);
            return (HardestNpsAtMost == null || hardest <= HardestNpsAtMost)
                && (HardestNpsAbove == null || hardest > HardestNpsAbove)
                && (HardestNpsBelow == null || hardest < HardestNpsBelow);
        }

        public IEnumerable<string> Problems()
        {
            if (MinNps > MaxNps) yield return "its minNps is above its maxNps.";
            if (MinSeconds > MaxSeconds) yield return "its minSeconds is above its maxSeconds.";
            if (UploadedWithinMonths <= 0) yield return "uploadedWithinMonths must be above 0.";
        }
    }
#pragma warning restore CS0649
}
