using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BeatFisher.BeatSaver;
using IPA.Utilities;

namespace BeatFisher.Maps
{
    /// <summary>
    /// Downloads a map into CustomLevels and waits for SongCore to load it.
    /// Extraction follows the same safety rules as BetterSongSearch: root-level files only, a size cap, and info.dat required.
    /// </summary>
    internal class MapDownloader
    {
        private const long MaxExtractedBytes = 200L * 1024 * 1024;
        private static readonly TimeSpan SongCoreTimeout = TimeSpan.FromSeconds(60);

        private readonly BeatSaverClient _client;

        public MapDownloader(BeatSaverClient client)
        {
            _client = client;
        }

        private static string CustomLevelsPath => Path.Combine(UnityGame.InstallPath, "Beat Saber_Data", "CustomLevels");

        /// <summary>Downloads (if needed) and returns the loaded level. Progress: 0..0.9 download+extract, then SongCore.</summary>
        public async Task<BeatmapLevel> DownloadAndLoad(MapRef map, Action<float> progress, CancellationToken token)
        {
            string hash = map.Hash;
            var existing = SongCore.Loader.GetLevelByHash(hash);
            if (existing != null)
                return existing;

            string url = string.IsNullOrEmpty(map.DownloadUrl) ? MapRef.DefaultDownloadUrl(hash) : map.DownloadUrl;
            byte[] zip = await _client.DownloadBytes(url, p => progress?.Invoke(p * 0.8f), token);

            string folder = UniqueFolder(Sanitize($"{map.Key} ({map.SongName} - {map.Mapper})"));
            await Task.Run(() => Extract(zip, folder), token);
            progress?.Invoke(0.9f);
            Plugin.Log.Info($"Downloaded {map} to {folder}");

            await RefreshSongCore(token);
            progress?.Invoke(1f);

            var level = SongCore.Loader.GetLevelByHash(hash);
            if (level == null)
                throw new Exception($"SongCore didn't load the map ({hash}).");
            return level;
        }

        private static void Extract(byte[] zipBytes, string folder)
        {
            using (var archive = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read))
            {
                var entries = archive.Entries
                    .Where(e => !string.IsNullOrEmpty(e.Name) && e.FullName == e.Name)   // root level only
                    .ToList();

                if (!entries.Any(e => e.Name.Equals("info.dat", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("Map zip has no info.dat.");
                if (entries.Sum(e => e.Length) > MaxExtractedBytes)
                    throw new InvalidDataException("Map zip is too large.");

                Directory.CreateDirectory(folder);
                try
                {
                    foreach (var entry in entries)
                    {
                        using (var source = entry.Open())
                        using (var target = File.Create(Path.Combine(folder, entry.Name)))
                            source.CopyTo(target);
                    }
                }
                catch
                {
                    try { Directory.Delete(folder, recursive: true); } catch { }
                    throw;
                }
            }
        }

        /// <summary>Asks SongCore to pick up new folders and waits for it to finish.</summary>
        private static async Task RefreshSongCore(CancellationToken token)
        {
            var loaded = new TaskCompletionSource<bool>();
            void OnLoaded(SongCore.Loader _, System.Collections.Concurrent.ConcurrentDictionary<string, BeatmapLevel> __) => loaded.TrySetResult(true);

            SongCore.Loader.SongsLoadedEvent += OnLoaded;
            try
            {
                // If a refresh is already running, let it finish first: it may have started before our folder existed
                if (SongCore.Loader.AreSongsLoading)
                {
                    await WithTimeout(loaded.Task, token);
                    loaded = new TaskCompletionSource<bool>();
                }
                SongCore.Loader.Instance.RefreshSongs(fullRefresh: false);
                await WithTimeout(loaded.Task, token);
            }
            finally
            {
                SongCore.Loader.SongsLoadedEvent -= OnLoaded;
            }
        }

        private static async Task WithTimeout(Task task, CancellationToken token)
        {
            var finished = await Task.WhenAny(task, Task.Delay(SongCoreTimeout, token));
            token.ThrowIfCancellationRequested();
            if (finished != task)
                throw new TimeoutException("Timed out waiting for SongCore to load songs.");
        }

        private static string Sanitize(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c.ToString(), "");
            name = name.Trim().TrimEnd('.');
            return name.Length > 80 ? name.Substring(0, 80).TrimEnd() : name;
        }

        private static string UniqueFolder(string name)
        {
            string path = Path.Combine(CustomLevelsPath, name);
            for (int i = 1; Directory.Exists(path); i++)
                path = Path.Combine(CustomLevelsPath, $"{name} ({i})");
            return path;
        }
    }
}
