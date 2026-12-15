using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace BeatFisher.BeatSaver
{
    /// <summary>Talks to the BeatSaver API and CDN with UnityWebRequest. Call from the main thread.</summary>
    internal class BeatSaverClient
    {
        private const string ApiBase = "https://api.beatsaver.com";
        private const int TimeoutSeconds = 15;

        private static string UserAgent => $"BeatFisher/{Plugin.Metadata.HVersion}";

        /// <summary>One page of random maps matching the query (BeatSaver returns 20).</summary>
        public async Task<List<MapDetail>> RandomMaps(PondQuery query, CancellationToken token)
        {
            using (var request = UnityWebRequest.Get($"{ApiBase}/search/text/0?{query.ToQueryString()}"))
            {
                await Send(request, token);
                var response = JsonConvert.DeserializeObject<SearchResponse>(request.downloadHandler.text);
                return response?.Docs ?? new List<MapDetail>();
            }
        }

        /// <summary>One map by its key, e.g. "1a2b3".</summary>
        public async Task<MapDetail> MapById(string key, CancellationToken token)
        {
            using (var request = UnityWebRequest.Get($"{ApiBase}/maps/id/{Uri.EscapeDataString(key)}"))
            {
                await Send(request, token);
                return JsonConvert.DeserializeObject<MapDetail>(request.downloadHandler.text);
            }
        }

        /// <summary>Downloads an image as a readable texture (so we can sample its colors). Caller owns it.</summary>
        public async Task<Texture2D> DownloadTexture(string url, CancellationToken token)
        {
            using (var request = UnityWebRequestTexture.GetTexture(url, nonReadable: false))
            {
                await Send(request, token);
                var texture = DownloadHandlerTexture.GetContent(request);
                texture.wrapMode = TextureWrapMode.Clamp;
                return texture;
            }
        }

        /// <summary>Downloads a file (e.g. a map zip), reporting progress 0..1 while it runs.</summary>
        public async Task<byte[]> DownloadBytes(string url, Action<float> progress, CancellationToken token)
        {
            using (var request = UnityWebRequest.Get(url))
            {
                request.SetRequestHeader("User-Agent", UserAgent);
                request.timeout = 120;
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    if (token.IsCancellationRequested)
                    {
                        request.Abort();
                        token.ThrowIfCancellationRequested();
                    }
                    progress?.Invoke(request.downloadProgress);
                    await Task.Delay(50);
                }

                if (request.result != UnityWebRequest.Result.Success)
                    throw new Exception($"GET {url} failed: {request.responseCode} {request.error}");
                progress?.Invoke(1f);
                return request.downloadHandler.data;
            }
        }

        /// <summary>Downloads an MP3 (BeatSaver song previews) as an AudioClip. Caller owns it.</summary>
        public async Task<AudioClip> DownloadAudio(string url, CancellationToken token)
        {
            using (var request = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG))
            {
                await Send(request, token);
                return DownloadHandlerAudioClip.GetContent(request);
            }
        }

        private static async Task Send(UnityWebRequest request, CancellationToken token)
        {
            request.SetRequestHeader("User-Agent", UserAgent);
            request.timeout = TimeoutSeconds;

            var tcs = new TaskCompletionSource<bool>();
            var operation = request.SendWebRequest();
            operation.completed += _ => tcs.TrySetResult(true);
            using (token.Register(() => { request.Abort(); tcs.TrySetCanceled(); }))
                await tcs.Task;

            token.ThrowIfCancellationRequested();
            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception($"{request.method} {request.url} failed: {request.responseCode} {request.error}");
        }
    }
}
