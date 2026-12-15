using System;
using System.Collections.Generic;
using BeatFisher.Data;
using BeatFisher.Fish;
using Zenject;

namespace BeatFisher.Core
{
    /// <summary>
    /// Keeps the Career journal's milestone counts, so <see cref="Unlocks"/> can answer "is it unlocked?" every tick.
    /// Only Career catches count. Milestones already met at startup unlock without a banner.
    /// </summary>
    internal class MilestoneTracker : IInitializable, IDisposable
    {
        private readonly CatchHistory _history;
        private readonly ModeRules _mode;
        private readonly Dictionary<Milestone, int> _counts = new Dictionary<Milestone, int>();

        public MilestoneTracker(CatchHistory history, ModeRules mode)
        {
            _history = history;
            _mode = mode;
        }

        /// <summary>Raised when a catch completes a milestone in Career.</summary>
        public event Action<Milestone> Completed;

        public void Initialize()
        {
            // The history holds the current mode's journal, so starting in Free Play needs the Career file
            var records = _mode.IsFreePlay ? CatchHistory.Load(CatchHistory.CareerFilePath) : _history.Records;
            foreach (var milestone in Milestone.All)
                _counts[milestone] = milestone.Count(records);
            _history.Changed += OnHistoryChanged;
        }

        public void Dispose() => _history.Changed -= OnHistoryChanged;

        public bool IsDone(Milestone milestone) => Count(milestone) >= milestone.Target;

        public string Label(Milestone milestone) => milestone.Label(Count(milestone));

        private int Count(Milestone milestone) => _counts.TryGetValue(milestone, out int count) ? count : 0;

        private void OnHistoryChanged()
        {
            if (_mode.IsFreePlay) return;
            foreach (var milestone in Milestone.All)
            {
                bool wasDone = IsDone(milestone);
                _counts[milestone] = milestone.Count(_history.Records);
                if (!wasDone && IsDone(milestone))
                {
                    Plugin.Log.Info($"Milestone: {milestone.Banner}");
                    Completed?.Invoke(milestone);
                }
            }
        }
    }
}
