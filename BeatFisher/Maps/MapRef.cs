namespace BeatFisher.Maps
{
    /// <summary>Just enough about a BeatSaver map to download it, show it and add it to a playlist.</summary>
    internal class MapRef
    {
        public string Key { get; set; }
        public string Hash { get; set; }
        public string SongName { get; set; }
        public string Mapper { get; set; }
        public string DownloadUrl { get; set; }
        public string CoverUrl { get; set; }

        // BeatSaver's CDN serves every version by hash; used when a record predates storing the URLs
        public static string DefaultDownloadUrl(string hash) => $"https://cdn.beatsaver.com/{hash.ToLowerInvariant()}.zip";
        public static string DefaultCoverUrl(string hash) => $"https://cdn.beatsaver.com/{hash.ToLowerInvariant()}.jpg";

        public override string ToString() => $"[{Key}] {SongName} by {Mapper}";
    }
}
