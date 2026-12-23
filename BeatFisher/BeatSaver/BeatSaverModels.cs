using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace BeatFisher.BeatSaver
{
    // Minimal subset of the BeatSaver API (https://api.beatsaver.com/docs) that the pond needs.

    internal class SearchResponse
    {
        [JsonProperty("docs")] public List<MapDetail> Docs { get; set; }
    }

    internal class MapDetail
    {
        [JsonProperty("id")] public string Id { get; set; }   // the map key, e.g. "1a2b3"
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("automapper")] public bool Automapper { get; set; }
        [JsonProperty("tags")] public List<string> Tags { get; set; }
        [JsonProperty("uploader")] public MapUploader Uploader { get; set; }
        [JsonProperty("metadata")] public MapMetadata Metadata { get; set; }
        [JsonProperty("stats")] public MapStats Stats { get; set; }
        [JsonProperty("versions")] public List<MapVersion> Versions { get; set; }
        [JsonProperty("uploaded")] public System.DateTime? Uploaded { get; set; }

        /// <summary>The published version (what the CDN serves), if any.</summary>
        public MapVersion PublishedVersion =>
            Versions?.LastOrDefault(v => v.State == "Published") ?? Versions?.LastOrDefault();
    }

    internal class MapUploader
    {
        [JsonProperty("name")] public string Name { get; set; }
    }

    internal class MapMetadata
    {
        [JsonProperty("bpm")] public float Bpm { get; set; }
        [JsonProperty("duration")] public int Duration { get; set; }   // seconds
        [JsonProperty("songName")] public string SongName { get; set; }
        [JsonProperty("songSubName")] public string SongSubName { get; set; }
        [JsonProperty("songAuthorName")] public string SongAuthorName { get; set; }
        [JsonProperty("levelAuthorName")] public string LevelAuthorName { get; set; }
    }

    internal class MapStats
    {
        [JsonProperty("upvotes")] public int Upvotes { get; set; }
        [JsonProperty("downvotes")] public int Downvotes { get; set; }
        [JsonProperty("score")] public float Score { get; set; }   // 0..1 rating
    }

    internal class MapVersion
    {
        [JsonProperty("hash")] public string Hash { get; set; }
        [JsonProperty("state")] public string State { get; set; }
        [JsonProperty("coverURL")] public string CoverUrl { get; set; }
        [JsonProperty("previewURL")] public string PreviewUrl { get; set; }
        [JsonProperty("downloadURL")] public string DownloadUrl { get; set; }
        [JsonProperty("diffs")] public List<MapDifficulty> Diffs { get; set; }

        /// <summary>For an installed map, whose difficulties have no NPS: the highest one if an earlier catch saved it. Only used to tell its species.</summary>
        [JsonIgnore] public float? KnownMaxNps { get; set; }

        /// <summary>The Standard difficulties, or every one if the map has none (and an empty list if it has no data).</summary>
        public List<MapDifficulty> StandardDiffs()
        {
            var diffs = Diffs ?? new List<MapDifficulty>();
            var standard = diffs.Where(d => d.Characteristic == "Standard").ToList();
            return standard.Count > 0 ? standard : diffs;
        }
    }

    internal class MapDifficulty
    {
        [JsonProperty("characteristic")] public string Characteristic { get; set; }   // Standard, OneSaber, ...
        [JsonProperty("difficulty")] public string Difficulty { get; set; }           // Easy ... ExpertPlus
        [JsonProperty("nps")] public float Nps { get; set; }
        [JsonProperty("njs")] public float Njs { get; set; }
        [JsonProperty("seconds")] public float Seconds { get; set; }
    }
}
