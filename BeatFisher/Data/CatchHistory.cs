using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BeatFisher.BeatSaver;
using BeatFisher.Core;
using BeatFisher.Fish;
using BeatFisher.Maps;
using IPA.Utilities;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Zenject;

namespace BeatFisher.Data
{
    /// <summary>
    /// Every fishing outcome of the current game mode: UserData/BeatFisher/history.json for Career,
    /// UserData/BeatFisher/FreePlay/history.json for Free Play. Switching modes switches journals.
    /// </summary>
    internal class CatchHistory : IInitializable, IDisposable
    {
        public static string CareerFilePath => Path.Combine(UnityGame.UserDataPath, "BeatFisher", "history.json");
        private static string FreePlayFilePath => Path.Combine(UnityGame.UserDataPath, "BeatFisher", "FreePlay", "history.json");

        private readonly ModeRules _mode;
        private List<CatchRecord> _records = new List<CatchRecord>();
        private Task _lastSave = Task.CompletedTask;

        public CatchHistory(ModeRules mode)
        {
            _mode = mode;
        }

        public IReadOnlyList<CatchRecord> Records => _records;

        private string FilePath => _mode.IsFreePlay ? FreePlayFilePath : CareerFilePath;

        public void Initialize()
        {
            _records = Load(FilePath);
            _mode.ModeChanged += OnModeChanged;
        }

        public void Dispose() => _mode.ModeChanged -= OnModeChanged;

        private void OnModeChanged()
        {
            _records = Load(FilePath);
            Changed?.Invoke();
        }

        /// <summary>Reads a history file (empty if there's none yet).</summary>
        public static List<CatchRecord> Load(string path)
        {
            try
            {
                if (File.Exists(path))
                    return JsonConvert.DeserializeObject<List<CatchRecord>>(File.ReadAllText(path)) ?? new List<CatchRecord>();
            }
            catch (Exception ex)
            {
                Plugin.Log.Warn($"Couldn't read catch history, starting a new one: {ex.Message}");
            }
            return new List<CatchRecord>();
        }

        public void Record(PondFish fish, CatchOutcome outcome)
        {
            if (fish == null) return;
            _records.Add(new CatchRecord
            {
                Time = DateTime.UtcNow,
                Outcome = outcome,
                Key = fish.Map.Id,
                Hash = fish.Version.Hash,
                SongName = fish.SongName,
                SongAuthor = fish.Map.Metadata?.SongAuthorName,
                Mapper = fish.Mapper,
                WeightKg = fish.Profile.WeightKg,
                FishDifficulty = fish.Profile.Difficulty,
                FishMotion = fish.Profile.Motion.ToString(),
                CoverUrl = fish.Version.CoverUrl,
                DownloadUrl = fish.Version.DownloadUrl,
                Bait = fish.BaitId,
                BaitGenre = fish.BaitGenre,
                Tags = fish.Map.Tags ?? new List<string>(),
                MaxNps = Species.MaxNps(fish.Version),
                Trait = fish.Profile.Trait == FishTrait.None ? null : fish.Profile.Trait.ToString(),
                Giant = fish.Profile.Giant,
                Rod = fish.RodId,
                FightSeconds = fish.FightSeconds,
            });
            Save();
            Changed?.Invoke();
        }

        /// <summary>Whether a fish of this species has been landed before.</summary>
        public bool HasLanded(FishVariant variant) => _records.Any(r => r.Landed && r.Species == variant);

        /// <summary>Whether this map has been landed before.</summary>
        public bool HasLanded(string hash) => _records.Any(r => r.Landed && string.Equals(r.Hash, hash, StringComparison.OrdinalIgnoreCase));

        /// <summary>Whether any fish of this family has been landed before.</summary>
        public bool HasLanded(FishFamily family) => _records.Any(r => r.Landed && r.Species?.Family == family);

        /// <summary>A map from the journal was downloaded after all. Its original outcome stays as it happened.</summary>
        public void MarkGrabbed(CatchRecord record)
        {
            if (record.GrabbedLater) return;
            record.GrabbedLater = true;
            Save();
            Changed?.Invoke();
        }

        /// <summary>Raised whenever a record is added or changed.</summary>
        public event Action Changed;

        private void Save()
        {
            string json = JsonConvert.SerializeObject(_records, Formatting.Indented);
            string path = FilePath;   // the mode could change before the write runs
            // Serialize writes so an older save can't land after a newer one
            _lastSave = _lastSave.ContinueWith(_ =>
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, json);
                }
                catch (Exception ex)
                {
                    Plugin.Log.Warn($"Couldn't save catch history: {ex.Message}");
                }
            }, TaskScheduler.Default);
        }
    }
}
