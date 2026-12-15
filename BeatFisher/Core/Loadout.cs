using System;
using System.Linq;
using BeatFisher.Configuration;
using BeatFisher.Fish;

namespace BeatFisher.Core
{
    /// <summary>
    /// The gear in use: the rod and bait picked, or what stands in while they can't be used, and the numbers the rod's stats give.
    /// Free Play's Rod tab sliders replace the rod's own ratings.
    /// </summary>
    internal class Loadout
    {
        private readonly PluginConfig _config;
        private readonly ModeRules _mode;
        private readonly Unlocks _unlocks;
        private readonly DevCheats _cheats;

        public Loadout(PluginConfig config, ModeRules mode, Unlocks unlocks, DevCheats cheats)
        {
            _config = config;
            _mode = mode;
            _unlocks = unlocks;
            _cheats = cheats;
        }

        // Rods

        /// <summary>The rod in use: the one picked, or (Career, if it's locked, e.g. picked in Free Play) the best unlocked one.</summary>
        public RodType CurrentRod
        {
            get
            {
                var picked = RodType.Find(_config.Rod);
                return !picked.Retired && _unlocks.IsUnlocked(picked) ? picked : RodType.All.Where(_unlocks.IsUnlocked).OrderBy(r => r.Level).LastOrDefault() ?? RodType.Starter;
            }
        }

        /// <summary>Raised after the rod changes (its look, the picker and the Free Play sliders follow).</summary>
        public event Action RodChanged;

        /// <summary>Picks a rod. In Free Play its stats are loaded into the Rod sliders, to tweak from there.</summary>
        public void SetRod(RodType rod)
        {
            _config.Rod = rod.Id;
            if (_mode.IsFreePlay)
            {
                _config.RodHandling = rod.Rating(RodStat.Handling);
                _config.RodCatchZone = rod.Rating(RodStat.CatchZone);
                _config.RodReelSpeed = rod.Rating(RodStat.ReelSpeed);
                _config.RodBiteSpeed = rod.Rating(RodStat.BiteSpeed);
            }
            Plugin.Log.Info($"Rod: {rod.Name}.");
            RodChanged?.Invoke();
        }

        /// <summary>A stat's rating in play: the rod's own in Career, the Rod tab's sliders in Free Play.</summary>
        public int Rating(RodStat stat)
        {
            if (!_mode.IsFreePlay) return CurrentRod.Rating(stat);
            return stat switch
            {
                RodStat.Handling => _config.RodHandling,
                RodStat.CatchZone => _config.RodCatchZone,
                RodStat.ReelSpeed => _config.RodReelSpeed,
                _ => _config.RodBiteSpeed,
            };
        }

        // The multipliers the game uses, from the ratings in play
        public float FightLength => RodStats.Value(RodStat.ReelSpeed, Rating(RodStat.ReelSpeed));
        public float WaitTime => RodStats.Value(RodStat.BiteSpeed, Rating(RodStat.BiteSpeed));
        public float ZoneSpeed => RodStats.Value(RodStat.Handling, Rating(RodStat.Handling));
        public float ZoneSize => RodStats.Value(RodStat.CatchZone, Rating(RodStat.CatchZone));

        // Baits

        /// <summary>Unlocked, and its maps can be played here (a mod bait needs its mod installed).</summary>
        public bool CanUse(Bait bait) => !bait.Retired && _unlocks.IsUnlocked(bait) && IsPlayable(bait);

        /// <summary>Whether its maps can be played here: the mod they need (if any) is installed.</summary>
        public bool IsPlayable(Bait bait) => bait.RequiredMod == null || IPA.Loader.PluginManager.GetPluginFromId(bait.RequiredMod) != null;

        /// <summary>The bait in use: the one picked, or (if it's locked or its mod is missing) the Classic Worm.</summary>
        public Bait CurrentBait
        {
            get
            {
                var picked = Bait.Find(_config.Bait);
                return CanUse(picked) ? picked : Bait.All[0];
            }
        }

        /// <summary>The player's choice for a bait that has one (the Genre Lure's genre), or null.</summary>
        public string ChoiceValue(Bait bait)
        {
            var choice = bait.Choice;
            if (choice == null) return null;
            return choice.Options.Any(o => o.value == _config.BaitGenre) ? _config.BaitGenre : choice.DefaultValue;
        }

        /// <summary>Changes whenever something that decides which fish are stocked changes, so stale fish can swim off.</summary>
        public string PondKey => $"{CurrentBait.Id}{(CurrentBait.Choice != null ? ":" + ChoiceValue(CurrentBait) : "")}|{_config.Mode}|{(_cheats.ForcedFamily != null ? DevCheats.FamilyOption(_cheats.ForcedFamily) : DevCheats.RandomOption)}";

        /// <summary>Raised after content files reload: rods and baits are new objects, so hold their ids, not the objects.</summary>
        public event Action ContentReloaded;

        public void NotifyContentReloaded()
        {
            ContentReloaded?.Invoke();
            RodChanged?.Invoke();
        }
    }
}
