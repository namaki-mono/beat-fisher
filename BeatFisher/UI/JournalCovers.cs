using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BeatFisher.BeatSaver;
using BeatFisher.Maps;
using UnityEngine;

namespace BeatFisher.UI
{
    /// <summary>Loads (from the installed map, or else BeatSaver) and caches cover sprites for the journal, one at a time, newest requests first.</summary>
    internal class JournalCovers : IDisposable
    {
        private readonly BeatSaverClient _client;
        private readonly OwnedMaps _owned;
        private readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        private readonly HashSet<string> _failed = new HashSet<string>();
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly LinkedList<(string hash, string url)> _queue = new LinkedList<(string, string)>();
        private bool _loading;

        /// <summary>Raised on the main thread when a cover finishes loading.</summary>
        public event Action<string> Loaded;

        public JournalCovers(BeatSaverClient client, OwnedMaps owned)
        {
            _client = client;
            _owned = owned;
        }

        public bool TryGet(string hash, out Sprite sprite) => _sprites.TryGetValue(hash, out sprite);

        /// <summary>Asks for a cover; already-cached or failed covers are ignored.</summary>
        public void Request(string hash, string url)
        {
            if (string.IsNullOrEmpty(hash) || _sprites.ContainsKey(hash) || _failed.Contains(hash)) return;
            foreach (var queued in _queue)
                if (queued.hash == hash) return;
            _queue.AddLast((hash, url));
            Pump();
        }

        public void ClearQueue() => _queue.Clear();

        private async void Pump()
        {
            if (_loading) return;
            _loading = true;
            try
            {
                while (_queue.Count > 0 && !_cts.IsCancellationRequested)
                {
                    var (hash, url) = _queue.First.Value;
                    _queue.RemoveFirst();
                    try
                    {
                        var texture = await _owned.LoadCover(hash, _cts.Token) ?? await _client.DownloadTexture(url, _cts.Token);
                        _sprites[hash] = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
                        Loaded?.Invoke(hash);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                    catch (Exception ex)
                    {
                        _failed.Add(hash);
                        Plugin.Log.Debug($"Journal cover for {hash} failed: {ex.Message}");
                    }
                    await Task.Yield();
                }
            }
            finally
            {
                _loading = false;
            }
        }

        public void Dispose()
        {
            _cts.Cancel();
            foreach (var sprite in _sprites.Values)
            {
                if (sprite == null) continue;
                UnityEngine.Object.Destroy(sprite.texture);
                UnityEngine.Object.Destroy(sprite);
            }
            _sprites.Clear();
        }
    }
}
