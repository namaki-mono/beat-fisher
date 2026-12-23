using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BeatFisher.Content;
using BeatFisher.Core;
using BeatFisher.Fish;
using BeatFisher.Minigame;
using IPA.Utilities;
using Newtonsoft.Json;
using UnityEngine;
using Zenject;
using static BeatFisher.Data.XpRules;

namespace BeatFisher.Data
{
    /// <summary>An XP award, for whoever shows it in the world.</summary>
    internal class XpGain
    {
        public int Amount { get; set; }
        /// <summary>Short reason, e.g. "Perfect catch!" (may be null).</summary>
        public string Reason { get; set; }
        /// <summary>Where to show it, or null for in front of the player.</summary>
        public Vector3? Position { get; set; }
        /// <summary>Seconds to wait before showing it (so it doesn't pile onto other popups).</summary>
        public float Delay { get; set; }
        /// <summary>The caller already showed the amount (the catch pop): no "+N XP" pop of its own.</summary>
        public bool Quiet { get; set; }
        public int OldLevel { get; set; }
        public int NewLevel { get; set; }
        public bool LeveledUp => NewLevel > OldLevel;
    }

    /// <summary>
    /// The player's angler level. XP comes from landing fish (tougher and bigger = more, clean fights = bonus),
    /// a little from fish that got away, and from clearing a caught map in game (harder map and better score = more;
    /// replays only pay what beats the best clear so far).
    /// Persisted to UserData/BeatFisher/angler.json; the first run is seeded from the catch history.
    /// </summary>
    internal class Angler : IInitializable
    {
        private class SaveData
        {
            public int TotalXp { get; set; }
            /// <summary>Per caught map (hash): the clear XP of its best clear so far.</summary>
            public Dictionary<string, int> BestClearXp { get; set; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            /// <summary>Old saves: maps paid the old flat clear bonus. Moved into <see cref="BestClearXp"/> on load.</summary>
            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
            public HashSet<string> ClearedHashes { get; set; }
        }

        private static string FilePath => Path.Combine(UnityGame.UserDataPath, "BeatFisher", "angler.json");

        private readonly CatchHistory _history;
        private readonly ModeRules _mode;
        private SaveData _data = new SaveData();
        private Task _lastSave = Task.CompletedTask;

        public Angler(CatchHistory history, ModeRules mode)
        {
            _history = history;
            _mode = mode;
        }

        /// <summary>Raised for every award, after the totals are updated.</summary>
        public event Action<XpGain> XpGained;

        public int TotalXp => _data.TotalXp;
        public int Level => LevelFor(_data.TotalXp);
        public string Title => TitleFor(Level);
        /// <summary>XP earned since reaching the current level.</summary>
        public int XpIntoLevel => _data.TotalXp - XpToReach(Level);
        /// <summary>XP the current level takes in total to get through.</summary>
        public int XpForNextLevel => XpForLevel(Level);

        public void Initialize()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    _data = JsonConvert.DeserializeObject<SaveData>(File.ReadAllText(FilePath)) ?? new SaveData();
                    _data.BestClearXp = new Dictionary<string, int>(_data.BestClearXp ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase);
                    if (_data.ClearedHashes != null)
                    {
                        foreach (var hash in _data.ClearedHashes)
                            if (!_data.BestClearXp.ContainsKey(hash)) _data.BestClearXp[hash] = LegacyClearXp;
                        _data.ClearedHashes = null;
                        Save();
                    }
                    return;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.Warn($"Couldn't read angler progress: {ex.Message}");
                return;   // don't overwrite a file we couldn't read
            }

            // First run with levels: credit the fish already in the history
            int seeded = 0;
            // (always the Career journal: Free Play catches never count)
            foreach (var record in CatchHistory.Load(CatchHistory.CareerFilePath))
            {
                bool owned = Bait.Find(record.Bait).FromOwnedMaps;
                if (record.Landed) seeded += XpForCatch(record.FishDifficulty, record.WeightKg, false, FishTraits.XpMultiplier(record.TraitKind), ownedMap: owned);
                else if (record.Outcome == CatchOutcome.Escaped) seeded += XpForEscape(owned);
            }
            _data.TotalXp = seeded;
            Save();
            Plugin.Log.Info($"Angler progress started from the catch history: {seeded} XP, level {Level} ({Title}).");
        }

        public XpGain Award(int amount, string reason, Vector3? position = null, float delay = 0f, bool quiet = false)
        {
            // Free Play earns nothing
            if (!_mode.EarnsProgress) return null;
            int oldLevel = Level;
            _data.TotalXp += Math.Max(0, amount);
            Save();
            var gain = new XpGain { Amount = amount, Reason = reason, Position = position, Delay = delay, Quiet = quiet, OldLevel = oldLevel, NewLevel = Level };
            Plugin.Log.Info($"+{amount} XP ({reason ?? "catch"}): {TotalXp} total, level {gain.NewLevel}{(gain.LeveledUp ? " - level up!" : "")}");
            XpGained?.Invoke(gain);
            return gain;
        }

        /// <summary>
        /// A level was cleared in game. If it's a map the player caught, pay what this clear is worth beyond the best
        /// clear of it so far (so replaying an easy map for XP pays nothing unless the score improves).
        /// </summary>
        public void OnLevelCleared(string hash, float nps, float scoreShare, bool fullCombo)
        {
            if (string.IsNullOrEmpty(hash) || !_mode.EarnsProgress) return;
            var record = _history.Records.LastOrDefault(r => r.Landed && string.Equals(r.Hash, hash, StringComparison.OrdinalIgnoreCase));
            if (record == null) return;

            int worth = XpForClear(nps, scoreShare, fullCombo);
            bool clearedBefore = _data.BestClearXp.TryGetValue(hash, out int best);
            Plugin.Log.Info($"Cleared {record.SongName}: {nps:F1} NPS, {scoreShare:P1}{(fullCombo ? ", full combo" : "")} = {worth} XP (best so far {(clearedBefore ? best.ToString() : "none")}).");
            if (worth <= best) return;

            _data.BestClearXp[hash] = worth;
            string song = UI.MapInfoText.Escape(record.SongName);
            string reason = clearedBefore ? Loc.Get("BF_POP_NEW_BEST", ("song", song)) : Loc.Get("BF_POP_CLEARED", ("song", song));
            if (fullCombo) reason += " " + Loc.Get("BF_POP_FULL_COMBO");
            Award(worth - best, reason, null, 1.5f);
        }

        private void Save()
        {
            string json = JsonConvert.SerializeObject(_data, Formatting.Indented);
            _lastSave = _lastSave.ContinueWith(_ =>
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                    File.WriteAllText(FilePath, json);
                }
                catch (Exception ex)
                {
                    Plugin.Log.Warn($"Couldn't save angler progress: {ex.Message}");
                }
            }, TaskScheduler.Default);
        }
    }
}
