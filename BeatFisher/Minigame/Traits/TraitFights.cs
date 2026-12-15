using System;
using BeatFisher.Fish;

namespace BeatFisher.Minigame.Traits
{
    /// <summary>Which fight each trait has. A trait with its own fight is one more line here; the rest fight plainly.</summary>
    internal static class TraitFights
    {
        public static TraitFight Create(FishTrait trait)
        {
            switch (trait)
            {
                case FishTrait.Teleporting: return new TeleportingFight();
                case FishTrait.Dancer: return new DancerFight();
                case FishTrait.Chonky: return new ChonkyFight();
                default: return new TraitFight();
            }
        }
    }
}
