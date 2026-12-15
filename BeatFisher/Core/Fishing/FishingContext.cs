using System;
using BeatFisher.BeatSaver;
using BeatFisher.Input;

namespace BeatFisher.Core.Fishing
{
    /// <summary>What the pieces of a fishing session genuinely share: the state, the hand on the rod and the fish on offer.</summary>
    internal class FishingContext
    {
        private readonly HandInput _input;
        private readonly FishingWorld _world;

        public FishingContext(HandInput input, FishingWorld world)
        {
            _input = input;
            _world = world;
        }

        public FishingState State { get; private set; } = FishingState.Idle;

        /// <summary>The hand holding the rod, or null if the rod is on its stand.</summary>
        public Hand? RodHand { get; set; }

        /// <summary>The fish (map) currently on offer.</summary>
        public PondFish CurrentFish { get; set; }

        /// <summary>One shared generator: separate ones made in the same tick can roll identical numbers on this runtime.</summary>
        public Random Rng { get; } = new Random();

        public event Action<FishingState> StateChanged;

        public bool IsDesktopHand(Hand hand) => hand == Hand.Right && _input.UseDesktopHand;

        public void SetState(FishingState state)
        {
            if (State == state) return;
            Plugin.Log.Info($"Fishing state: {State} -> {state}");
            State = state;
            _world.Bobber.TightHang = state == FishingState.WindingUp;
            if (state != FishingState.Waiting)
                _world.TraitTell.Stop();
            StateChanged?.Invoke(state);
        }
    }
}
