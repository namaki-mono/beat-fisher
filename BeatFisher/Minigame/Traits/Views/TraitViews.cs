using BeatFisher.Fish;

namespace BeatFisher.Minigame.Traits.Views
{
    /// <summary>Which view each trait has. A new trait is one more line here.</summary>
    internal static class TraitViews
    {
        public static TraitView Create(FishTrait trait)
        {
            switch (trait)
            {
                case FishTrait.Teleporting: return new TeleportingView();
                case FishTrait.Dancer: return new DancerView();
                case FishTrait.Chonky: return new ChonkyView();
                case FishTrait.Golden: return new GoldenView();
                case FishTrait.Spinny: return new SpinnyView();
                case FishTrait.Chameleon: return new ChameleonView();
                default: return new TraitView();
            }
        }
    }
}
