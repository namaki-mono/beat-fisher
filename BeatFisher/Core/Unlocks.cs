using System.Linq;
using BeatFisher.Content;
using BeatFisher.Data;
using BeatFisher.Fish;
using UnityEngine;

namespace BeatFisher.Core
{
    /// <summary>What the player has unlocked: everything in Free Play, otherwise by angler level and fishing log milestones.</summary>
    internal class Unlocks
    {
        private readonly ModeRules _mode;
        private readonly Angler _angler;
        private readonly MilestoneTracker _milestones;

        public Unlocks(ModeRules mode, Angler angler, MilestoneTracker milestones)
        {
            _mode = mode;
            _angler = angler;
            _milestones = milestones;
        }

        public bool IsUnlocked(IUnlockable item) => _mode.IsFreePlay || item.Unlock.IsMet(_angler.Level, _milestones.IsDone);

        public bool IsUnlocked(CosmeticSlot slot) => IsUnlocked(Cosmetics.Unlockable(slot));

        /// <summary>What a locked item shows it's waiting for: "Lv 19", or its milestone's "12/25 species".</summary>
        public string LockedLabel(IUnlockable item) => item.Unlock.Milestone != null ? _milestones.Label(item.Unlock.Milestone) : Loc.Get("BF_UNLOCK_LEVEL", ("level", item.Unlock.Level));

        /// <summary>The note a locked item on display shows in place of its description.</summary>
        public string LockedNote(IUnlockable item) => item.Unlock.Milestone != null
            ? Loc.Get("BF_UNLOCK_LOCKED", ("goal", LockedLabel(item)))
            : Loc.Get("BF_UNLOCK_LOCKED_LEVEL", ("level", item.Unlock.Level));

        /// <summary>The next level-up unlock in Career, or null when they're all unlocked.</summary>
        public (string kind, string name, Color color, int level)? NextUnlock
        {
            get
            {
                foreach (var u in Unlockables.UnlocksBetween(_angler.Level, int.MaxValue)) return u;
                return null;
            }
        }

        /// <summary>How many more unlocks share the level of <see cref="NextUnlock"/>.</summary>
        public int NextUnlockExtras => NextUnlock is var (_, _, _, level) ? Unlockables.UnlocksBetween(level - 1, level).Count() - 1 : 0;
    }
}
