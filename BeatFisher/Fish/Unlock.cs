using System;
using System.Collections.Generic;
using System.Linq;
using BeatFisher.Content;
using UnityEngine;

namespace BeatFisher.Fish
{
    internal enum UnlockKind
    {
        Rod,
        Bait,
        Look,
        TackleBox,
        RodContainer,
        Decoration,
    }

    /// <summary>What unlocks something in Career: an angler level, or a fishing log milestone (<see cref="Level"/> is then 0).</summary>
    internal sealed class Unlock
    {
        public int Level { get; }
        public Milestone Milestone { get; }

        public Unlock(int level) => Level = level;
        public Unlock(Milestone milestone) => Milestone = milestone;

        /// <summary>Whether a player at this level, with these milestones done, has it.</summary>
        public bool IsMet(int level, Func<Milestone, bool> milestoneDone) => Milestone != null ? milestoneDone(Milestone) : level >= Level;

        /// <summary>Unlocked from the start.</summary>
        public static readonly Unlock Starter = new Unlock(1);
    }

    /// <summary>Anything the ladder can unlock. Add a new catalog by implementing this and listing it in <see cref="Unlockables"/>.</summary>
    internal interface IUnlockable
    {
        /// <summary>Its id on the ladder: "rod:twig".</summary>
        string UnlockId { get; }
        UnlockKind Kind { get; }
        /// <summary>Its name as the level-up banner and "Next unlock" show it.</summary>
        string UnlockName { get; }
        /// <summary>A color to show it by in banners.</summary>
        Color Swatch { get; }
        Unlock Unlock { get; }
    }

    /// <summary>Every unlockable item in the game, however it's stored.</summary>
    internal static class Unlockables
    {
        public static IEnumerable<IUnlockable> All => RodType.All.Cast<IUnlockable>().Concat(Bait.All).Concat(Fixed);

        /// <summary>The unlockables that live in code rather than in content files.</summary>
        public static IEnumerable<IUnlockable> Fixed =>
            Cosmetics.Slots.Select(Cosmetics.Unlockable)
                .Concat(Skin.All)
                .Concat(Decoration.All.Where(d => !d.IsEmpty));

        public static IUnlockable Find(string unlockId) => All.FirstOrDefault(u => u.UnlockId == unlockId);

        /// <summary>The kind's word beside an unlock's name ("Next unlock": "Chill Worm (bait)").</summary>
        public static string Word(UnlockKind kind)
        {
            switch (kind)
            {
                case UnlockKind.Rod: return Loc.Get("BF_KIND_ROD");
                case UnlockKind.Bait: return Loc.Get("BF_KIND_BAIT");
                case UnlockKind.Look: return Loc.Get("BF_KIND_LOOK");
                case UnlockKind.TackleBox: return Loc.Get("BF_KIND_TACKLE_BOX");
                case UnlockKind.RodContainer: return Loc.Get("BF_KIND_ROD_CONTAINER");
                default: return Loc.Get("BF_KIND_DECORATION");
            }
        }

        /// <summary>An item's unlock from the ladder in force.</summary>
        public static Unlock Of(string unlockId) => Ladder.Current.For(unlockId);

        /// <summary>What unlocks on reaching each level from just after <paramref name="fromLevel"/> up to <paramref name="toLevel"/>.</summary>
        public static IEnumerable<(string kind, string name, Color color, int level)> UnlocksBetween(int fromLevel, int toLevel) =>
            Ladder.Current.Entries
                .Where(e => e.unlock.Milestone == null && e.unlock.Level > fromLevel && e.unlock.Level <= toLevel)
                .Select(e => (item: Find(e.id), level: e.unlock.Level))
                .Where(u => u.item != null)
                .Select(u => (Word(u.item.Kind), u.item.UnlockName, u.item.Swatch, u.level));

        /// <summary>What a milestone unlocks.</summary>
        public static IEnumerable<(string kind, string name, Color color)> UnlocksFor(Milestone milestone) =>
            Ladder.Current.Entries
                .Where(e => e.unlock.Milestone == milestone)
                .Select(e => Find(e.id))
                .Where(item => item != null)
                .Select(item => (Word(item.Kind), item.UnlockName, item.Swatch));
    }
}
