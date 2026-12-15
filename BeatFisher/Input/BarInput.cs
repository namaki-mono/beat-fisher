using BeatFisher.Minigame;
using UnityEngine;

namespace BeatFisher.Input
{
    /// <summary>Turns controller state into catch-zone control for the minigame.</summary>
    internal interface IBarInput
    {
        BarControlMode Mode { get; }
        /// <summary>Called when the fight starts (after the hook settles), e.g. to calibrate.</summary>
        void Begin();
        float Read();
    }

    /// <summary>Hold the trigger to rise, release to fall.</summary>
    internal class TriggerBarInput : IBarInput
    {
        private readonly HandInput _input;
        private readonly Hand _hand;

        public TriggerBarInput(HandInput input, Hand hand)
        {
            _input = input;
            _hand = hand;
        }

        public BarControlMode Mode => BarControlMode.Acceleration;
        public void Begin() { }
        public float Read() => _input.TriggerHeld(_hand) ? 1f : 0f;
    }

    /// <summary>
    /// Rod pitch relative to the pose at the start of the fight sets the zone's velocity:
    /// tip up = rise, tip down = fall, level = slow sink.
    /// </summary>
    internal class TiltBarInput : IBarInput
    {
        private const float FullTiltDegrees = 22f;
        private const float DeadzoneDegrees = 2f;

        private readonly Transform _rod;
        private readonly float _sensitivity;
        private float _neutralPitch;

        public TiltBarInput(Transform rod, float sensitivity)
        {
            _rod = rod;
            _sensitivity = Mathf.Max(0.1f, sensitivity);
        }

        public BarControlMode Mode => BarControlMode.Velocity;

        public void Begin() => _neutralPitch = Pitch();

        /// <summary>Degrees the rod is tilted from its calibrated pose at the last Read (for the debug overlay).</summary>
        public float LastDelta { get; private set; }
        /// <summary>The control value (-1..1) the last Read produced.</summary>
        public float LastControl { get; private set; }

        public float Read()
        {
            float delta = Mathf.DeltaAngle(_neutralPitch, Pitch());
            LastDelta = delta;
            if (Mathf.Abs(delta) < DeadzoneDegrees) return LastControl = 0f;
            delta -= Mathf.Sign(delta) * DeadzoneDegrees;
            return LastControl = Mathf.Clamp(delta * _sensitivity / FullTiltDegrees, -1f, 1f);
        }

        /// <summary>Degrees above the horizon that the rod points.</summary>
        private float Pitch() => Mathf.Asin(Mathf.Clamp(_rod.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
    }
}
