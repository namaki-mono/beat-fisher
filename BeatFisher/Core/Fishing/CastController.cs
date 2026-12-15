using BeatFisher.Input;
using UnityEngine;

namespace BeatFisher.Core.Fishing
{
    /// <summary>
    /// The cast, from the trigger going down to the bobber leaving the rod: tracks the swing while winding up, then launches.
    /// <see cref="CastPlanner"/> holds the math; this reads the player and launches the bobber.
    /// A limp swing drops back to holding the rod. The desktop hand has no swing, so it has a charged cast instead.
    /// </summary>
    internal class CastController
    {
        private const float DesktopChargeTime = 1f;
        private const float DebugCastStrength = 0.7f;

        private readonly FishingContext _context;
        private readonly FishingTelemetry _telemetry;
        private readonly HandInput _input;
        private readonly FishingWorld _world;
        private readonly VelocityTracker _tipTracker = new VelocityTracker();
        private float _windUpStart;

        public CastController(FishingContext context, FishingTelemetry telemetry, HandInput input, FishingWorld world)
        {
            _context = context;
            _telemetry = telemetry;
            _input = input;
            _world = world;
        }

        /// <summary>Desktop casting is a charged cast (hold trigger/Space): 0–1 over <see cref="DesktopChargeTime"/>.</summary>
        public float DesktopCharge =>
            _context.State == FishingState.WindingUp ? Mathf.Clamp01((Time.time - _windUpStart) / DesktopChargeTime) : 0f;

        public void BeginWindUp()
        {
            _tipTracker.Reset();
            _windUpStart = Time.time;
            _context.SetState(FishingState.WindingUp);
        }

        public void TickWindUp(Hand hand)
        {
            _tipTracker.Sample(_world.Rod.AimTip.position, Time.time, Time.deltaTime);
            if (_input.TriggerUp(hand))
            {
                if (_context.IsDesktopHand(hand))
                    CastTowardView(DesktopCharge);
                else
                    ReleaseCast();
            }
        }

        /// <summary>Debug key C: a cast along the view at medium power.</summary>
        public void QuickCast() => CastTowardView(DebugCastStrength);

        private void ReleaseCast()
        {
            Vector3 view = CastPlanner.FlatForward(_input.HeadRotation);
            _tipTracker.BestForwardSwing(Time.time, CastPlanner.T.SwingWindow, CastPlanner.T.SwingSpan, view, out var swing, out float age);

            // A limp release (or only a backswing) just drops back to holding
            float tipSpeed = swing.magnitude;
            if (tipSpeed < CastPlanner.T.MinSpeed)
            {
                _telemetry.LastCast = $"tip {tipSpeed:F1} m/s → <color=#ff8080>too slow</color>";
                Plugin.Log.Info($"Cast fizzled: launch speed {tipSpeed:F2} m/s (min {CastPlanner.T.MinSpeed}).");
                _context.SetState(FishingState.RodHeld);
                return;
            }

            Vector3 velocity = CastPlanner.Velocity(swing, view);
            float pitch = Mathf.Asin(velocity.normalized.y) * Mathf.Rad2Deg;
            float swingPitch = Mathf.Asin(swing.normalized.y) * Mathf.Rad2Deg;
            float aimAngle = Vector3.SignedAngle(view, new Vector3(velocity.x, 0f, velocity.z), Vector3.up);
            _telemetry.LastCast = $"tip {tipSpeed:F1} m/s, {age:F2} s before release, pitch {swingPitch:F0}° → {pitch:F0}°, aim {aimAngle:F0}° → <color=#8be08a>{velocity.magnitude:F1} m/s</color>";
            Plugin.Log.Info($"Cast: tip {tipSpeed:F2} m/s, peak {age:F2} s before release, launch {velocity.magnitude:F2} m/s, " +
                            $"swing pitch {swingPitch:F0}°, launch pitch {pitch:F0}°, aim {aimAngle:F0}°.");
            Launch(velocity);
        }

        /// <summary>Casts straight along the view at a strength of 0–1 (desktop testing).</summary>
        private void CastTowardView(float strength)
        {
            Vector3 velocity = CastPlanner.DesktopVelocity(strength, CastPlanner.FlatForward(_input.HeadRotation));
            _telemetry.LastCast = $"desktop cast, strength {strength:F2} → <color=#8be08a>{velocity.magnitude:F1} m/s</color>";
            Launch(velocity);
        }

        private void Launch(Vector3 velocity)
        {
            _world.Bobber.Launch(velocity);
            _world.Line.Slack = 0.08f;
            _context.SetState(FishingState.BobberFlight);
        }
    }
}
