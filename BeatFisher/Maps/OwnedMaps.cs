using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using BeatFisher.BeatSaver;
using BeatFisher.Core;
using BeatFisher.Data;
using BeatFisher.Fish;
using UnityEngine;
using Random = System.Random;

namespace BeatFisher.Maps
{
    /// <summary>
    /// The custom maps installed here (SongCore's list, without WIP maps), for baits that catch only those. The game already has their
    /// details, covers and songs, so nothing here uses the network. Species tags come from earlier catches in the journal.
    /// </summary>
    internal class OwnedMaps
    {
        private const int CoverSize = 256;
        private const int SongsLoadingCheckMs = 500;
        // Folders are named "11c74 (Song - Mapper)" by this mod and most downloaders
        private static readonly Regex KeyInFolderName = new Regex(@"^([0-9a-f]{1,6}) \(", RegexOptions.IgnoreCase);

        private readonly CatchHistory _history;
        private readonly Random _rng = new Random();
        private readonly List<string> _bag = new List<string>();   // folders still to come up, in shuffled order

        public OwnedMaps(CatchHistory history)
        {
            _history = history;
        }

        /// <summary>SongCore has finished loading the songs.</summary>
        public bool Ready => SongCore.Loader.AreSongsLoaded && !SongCore.Loader.AreSongsLoading;

        /// <summary>
        /// The next map, in an order that only repeats once every map has come up. Nulls if there's none to give: nothing installed,
        /// or no map of <paramref name="family"/> (null for any).
        /// </summary>
        public (MapDetail map, BeatmapLevel level) Next(FishFamily family)
        {
            // Twice around at most: what's left of the bag, then a full one
            for (int left = SongCore.Loader.CustomLevels.Count * 2; left > 0; left--)
            {
                if (_bag.Count == 0) _bag.AddRange(SongCore.Loader.CustomLevels.Keys.OrderBy(_ => _rng.Next()));
                string folder = _bag[_bag.Count - 1];
                _bag.RemoveAt(_bag.Count - 1);

                // Deleted since the bag was filled
                if (!SongCore.Loader.CustomLevels.TryGetValue(folder, out var level)) continue;
                string hash = SongCore.Collections.GetCustomLevelHash(level.levelID);
                if (string.IsNullOrEmpty(hash)) continue;

                var caught = _history.Records.Where(r => string.Equals(r.Hash, hash, StringComparison.OrdinalIgnoreCase)).ToList();
                var tags = caught.LastOrDefault(r => r.Tags != null && r.Tags.Count > 0)?.Tags ?? new List<string>();
                if (family != null && Species.Classify(tags, 0f).Family != family) continue;

                var key = KeyInFolderName.Match(Path.GetFileName(folder.TrimEnd('/', '\\')));
                return (new MapDetail
                {
                    Id = key.Success ? key.Groups[1].Value.ToLowerInvariant() : null,
                    Name = level.songName,
                    Tags = new List<string>(tags),
                    Metadata = new MapMetadata
                    {
                        Bpm = level.beatsPerMinute,
                        Duration = Mathf.RoundToInt(level.songDuration),
                        SongName = level.songName,
                        SongSubName = level.songSubName,
                        SongAuthorName = level.songAuthorName,
                        LevelAuthorName = string.Join(", ", level.allMappers),
                    },
                    Versions = new List<MapVersion>
                    {
                        new MapVersion
                        {
                            Hash = hash,
                            Diffs = GameCompat.Difficulties(level),
                            // An untagged map's species goes by its notes per second, which an earlier catch from BeatSaver saved
                            KnownMaxNps = caught.LastOrDefault(r => r.MaxNps > 0f)?.MaxNps,
                        },
                    },
                }, level);
            }
            return (null, null);
        }

        /// <summary>An installed map's cover, or null if the map isn't installed or its cover can't be read. Caller owns it.</summary>
        public async Task<Texture2D> LoadCover(string hash, CancellationToken token)
        {
            // The dock asks for its covers as the menu starts, before SongCore knows any map
            while (!Ready) await Task.Delay(SongsLoadingCheckMs, token);
            var level = string.IsNullOrEmpty(hash) ? null : SongCore.Loader.GetLevelByHash(hash);
            return level == null ? null : await LoadCover(level, token);
        }

        /// <summary>
        /// The level's cover as a small readable texture, or null. Caller owns it. Not taken from the level's own GetCoverSpriteAsync, which
        /// freezes the game for up to 0.3 s on big covers.
        /// </summary>
        public async Task<Texture2D> LoadCover(BeatmapLevel level, CancellationToken token)
        {
            string path = GameCompat.CoverPath(level);
            if (path == null) return null;
            try
            {
                var full = await MediaAsyncLoader.LoadTextureAsync(path, token);
                if (full == null) return null;
                try { return Shrink(full); }
                finally { UnityEngine.Object.Destroy(full); }
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                Plugin.Log.Debug($"Couldn't read the installed cover of {level.songName}: {ex.Message}");
                return null;
            }
        }

        private static Texture2D Shrink(Texture full)
        {
            float scale = Mathf.Min(1f, (float)CoverSize / Mathf.Max(full.width, full.height));
            int width = Mathf.Max(1, Mathf.RoundToInt(full.width * scale)), height = Mathf.Max(1, Mathf.RoundToInt(full.height * scale));
            var previous = RenderTexture.active;
            var source = full;
            RenderTexture step = null;
            // Halving at most each time: one big jump skips pixels and looks jagged
            do
            {
                var next = RenderTexture.GetTemporary(Mathf.Max(width, source.width / 2), Mathf.Max(height, source.height / 2), 0,
                    RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(source, next);
                if (step != null) RenderTexture.ReleaseTemporary(step);
                source = step = next;
            }
            while (source.width > width || source.height > height);

            RenderTexture.active = step;
            var cover = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            cover.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            cover.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(step);
            return cover;
        }
    }
}
