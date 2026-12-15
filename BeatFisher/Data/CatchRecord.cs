using System;
using System.Collections.Generic;
using BeatFisher.Fish;
using BeatFisher.Maps;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace BeatFisher.Data
{
    internal enum CatchOutcome
    {
        Played,     // caught, downloaded and opened
        Kept,       // caught and downloaded
        Released,   // caught and thrown back
        Escaped,    // lost during the fight
        Missed,     // bit, but wasn't hooked in time
        Spooked,    // scared off by an early hook attempt
    }

    internal class CatchRecord
    {
        public DateTime Time { get; set; }
        [JsonConverter(typeof(StringEnumConverter))]
        public CatchOutcome Outcome { get; set; }
        public string Key { get; set; }
        public string Hash { get; set; }
        public string SongName { get; set; }
        public string SongAuthor { get; set; }
        public string Mapper { get; set; }
        public float WeightKg { get; set; }
        public float FishDifficulty { get; set; }
        public string FishMotion { get; set; }
        public string CoverUrl { get; set; }
        public string DownloadUrl { get; set; }
        /// <summary>Downloaded later from the journal (the original outcome is kept as it happened).</summary>
        public bool GrabbedLater { get; set; }
        /// <summary>The bait that caught (or nearly caught) this fish.</summary>
        public string Bait { get; set; }
        /// <summary>The Genre Lure's genre tag (null for other baits).</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string BaitGenre { get; set; }

        [JsonIgnore] public string BaitLabel => string.IsNullOrEmpty(Bait) ? null : Fish.Bait.Label(Bait, BaitGenre);
        /// <summary>The map's BeatSaver tags and highest Standard NPS, for working out its species (null on older records).</summary>
        public List<string> Tags { get; set; }
        public float? MaxNps { get; set; }
        /// <summary>The fish's trait ("Golden"), or null for none.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string Trait { get; set; }

        /// <summary>Rolled a giant's weight (not known on records from before this was saved).</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool Giant { get; set; }

        /// <summary>The rod it was fished with (null on records from before rods).</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string Rod { get; set; }

        /// <summary>How long the catch bar fight lasted (null if there was no fight, or on records from before this was saved).</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public float? FightSeconds { get; set; }

        [JsonIgnore] public FishTrait TraitKind => FishTraits.Parse(Trait);

        /// <summary>The fish's species, or null for records from before species existed ("Unidentified").</summary>
        [JsonIgnore] public FishVariant Species => _species ?? (_species = Fish.Species.Classify(Tags, MaxNps));
        private FishVariant _species;

        /// <summary>Landed = reeled all the way in (whatever was chosen after).</summary>
        [JsonIgnore] public bool Landed => Outcome == CatchOutcome.Played || Outcome == CatchOutcome.Kept || Outcome == CatchOutcome.Released;

        public MapRef ToMapRef() => new MapRef
        {
            Key = Key,
            Hash = Hash,
            SongName = SongName,
            Mapper = Mapper,
            DownloadUrl = string.IsNullOrEmpty(DownloadUrl) ? MapRef.DefaultDownloadUrl(Hash) : DownloadUrl,
            CoverUrl = string.IsNullOrEmpty(CoverUrl) ? MapRef.DefaultCoverUrl(Hash) : CoverUrl,
        };
    }

}
