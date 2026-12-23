using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using BeatFisher.Configuration;
using BeatFisher.Core;
using BeatFisher.Fish;
using BeatFisher.Maps;
using Zenject;
using Random = System.Random;

namespace BeatFisher.BeatSaver
{
    /// <summary>
    /// Keeps a couple of fish (random maps with their covers already downloaded) ready, so a bite never
    /// waits on the network. Maps the player already has (or caught before) can bite again: a surprise repeat is
    /// part of the fun. A bait for owned maps stocks the installed ones instead, without the network.
    /// Backs off when there's nothing to stock or BeatSaver is unreachable.
    /// </summary>
    internal class MapPrefetcher : IInitializable, IDisposable
    {
        private const int ReadyTarget = 2;
        private static readonly int[] RetryDelaysMs = { 5000, 15000, 30000, 60000 };
        private const int SongsLoadingCheckMs = 500;

        private readonly BeatSaverClient _client;
        private readonly PluginConfig _config;
        private readonly ModeRules _mode;
        private readonly Loadout _loadout;
        private readonly DevCheats _cheats;
        private readonly OwnedMaps _owned;
        private readonly Queue<MapDetail> _candidates = new Queue<MapDetail>();
        private readonly Queue<PondFish> _ready = new Queue<PondFish>();
        private readonly Random _rng = new Random();
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private bool _filling;
        private int _failures;
        private DateTime _retryAt;     // after a failure, nothing is stocked before this (UTC)
        private int _generation;   // bumped on bait / mode / forced family change; stale fetches are dropped

        /// <summary>False while there's nothing to stock: BeatSaver can't be reached, or the bait wants installed maps and there are none.</summary>
        public bool Online { get; private set; } = true;
        public int ReadyCount => _ready.Count;

        public MapPrefetcher(BeatSaverClient client, PluginConfig config, ModeRules mode, Loadout loadout, DevCheats cheats, OwnedMaps owned)
        {
            _client = client;
            _config = config;
            _mode = mode;
            _loadout = loadout;
            _cheats = cheats;
            _owned = owned;
        }

        public void Initialize()
        {
            _mode.PondChanged += Restock;
            Refill();
        }

        public void Dispose()
        {
            _mode.PondChanged -= Restock;
            _cts.Cancel();
            while (_ready.Count > 0)
                _ready.Dequeue().Dispose();
        }

        /// <summary>
        /// Pond filters changed: forget fetched-but-unstocked maps so new ones match. Already-stocked fish stay
        /// (at most a couple), so the next bite is never delayed.
        /// </summary>
        public void InvalidateCandidates()
        {
            _generation++;
            _candidates.Clear();
            _retryAt = default;
            Refill();
        }

        /// <summary>
        /// The bait (or the mode, or the forced family) changed: everything fetched or stocked for the old one goes
        /// back in the lake, and the pond restocks with fish that match.
        /// </summary>
        public void Restock()
        {
            _generation++;
            _candidates.Clear();
            while (_ready.Count > 0)
                _ready.Dequeue().Dispose();
            Online = true;
            _retryAt = default;
            Refill();
        }

        /// <summary>Takes the next ready fish, if any, and starts fetching a replacement.</summary>
        public bool TryTake(out PondFish fish)
        {
            fish = _ready.Count > 0 ? _ready.Dequeue() : null;
            Refill();
            return fish != null;
        }

        private async void Refill()
        {
            // Asked every frame while nothing bites, so a retry delay has to be waited out here
            if (_filling || DateTime.UtcNow < _retryAt) return;
            _filling = true;
            var token = _cts.Token;
            int generation = _generation;
            try
            {
                // Nothing is fetched while the mod is switched off
                while (_config.Enabled && _ready.Count < ReadyTarget && !token.IsCancellationRequested)
                {
                    generation = _generation;
                    var bait = _loadout.CurrentBait;
                    var family = _cheats.ForcedFamily;
                    string pondKey = _loadout.PondKey;

                    MapDetail map;
                    BeatmapLevel level = null;   // the installed map, for a bait that catches those
                    if (bait.FromOwnedMaps)
                    {
                        if (!_owned.Ready)
                        {
                            await Task.Delay(SongsLoadingCheckMs, token);   // then look again, in case the bait changed meanwhile
                            continue;
                        }
                        (map, level) = _owned.Next(family);
                        if (map == null) throw new Exception("there are no installed maps to catch");
                        Online = true;
                        _failures = 0;
                    }
                    else
                    {
                        if (_candidates.Count == 0)
                            await FetchCandidates(bait, family, generation, token);

                        if (_candidates.Count == 0 || generation != _generation) continue;
                        map = _candidates.Dequeue();
                    }
                    var version = map.PublishedVersion;
                    string genre = _loadout.ChoiceValue(bait);
                    if (version == null || string.IsNullOrEmpty(version.Hash) || !bait.Accepts(map))
                        continue;
                    // A map with two style tags is its rarer one's fish, so the tag filter alone can let others through
                    if (family != null && Species.Classify(map, version)?.Family != family)
                        continue;

                    var cover = level != null ? await _owned.LoadCover(level, token) : await _client.DownloadTexture(version.CoverUrl, token);
                    var fish = new PondFish(map, version, cover, FishProfileFactory.FromMap(map, version, _rng), bait.Id, pondKey, genre) { Local = level };
                    if (token.IsCancellationRequested || generation != _generation)
                    {
                        // Canceled, or the bait changed while the cover was downloading
                        fish.Dispose();
                        if (token.IsCancellationRequested) break;
                        continue;
                    }
                    _ready.Enqueue(fish);
                    Plugin.Log.Debug($"Pond stocked ({Bait.Label(bait.Id, fish.BaitGenre)}): {fish}");
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (generation != _generation)
                {
                    // The bait changed while this was failing (e.g. offline): don't make the new one wait
                    _filling = false;
                    Refill();
                    return;
                }
                Plugin.Log.Warn($"Couldn't stock the pond: {ex.Message}");
                Online = false;
                int delay = RetryDelaysMs[Math.Min(_failures++, RetryDelaysMs.Length - 1)];
                var retryAt = _retryAt = DateTime.UtcNow.AddMilliseconds(delay);
                _filling = false;
                try { await Task.Delay(delay, token); }
                catch (OperationCanceledException) { return; }
                if (_retryAt != retryAt) return;   // a new bait already started over
                _retryAt = default;
                Refill();
                return;
            }
            _filling = false;
        }

        private async Task FetchCandidates(Bait bait, FishFamily family, int generation, CancellationToken token)
        {
            var query = new PondQuery { MinRating = _config.MinRating, MinUpvotes = _config.MinUpvotes };
            bait.Apply(query, _loadout.ChoiceValue(bait));
            if (family != null)
                query.AddTags(FamilyTags(family));
            var maps = await _client.RandomMaps(query, token);
            if (maps.Count == 0)
                throw new Exception($"no maps match the pond filters ({query})");
            Online = true;
            _failures = 0;
            if (generation != _generation) return;   // the bait changed while we were asking
            foreach (var map in maps)
                if (!map.Automapper)
                    _candidates.Enqueue(map);
            Plugin.Log.Debug($"Fetched {maps.Count} random maps ({query}).");
        }

        /// <summary>The tag query for one family: its style tag, or (Wild) none of them.</summary>
        private static string FamilyTags(FishFamily family) => family.StyleTag ?? string.Join(",",
            Species.Families.Where(f => f.StyleTag != null).Select(f => "!" + f.StyleTag));
    }
}
