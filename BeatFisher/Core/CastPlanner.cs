using BeatFisher.Content;
using UnityEngine;

namespace BeatFisher.Core
{
    /// <summary>
    /// Turns a swing into a launch: the rod tip's speed and its real direction, with the pitch lifted and kept in a
    /// castable range, so the swing and the release timing decide where the bobber goes (the lake can be missed).
    /// </summary>
    internal static class CastPlanner
    {
        /// <summary>The numbers are in balance.json.</summary>
        public static CastingTuning T => Tuning.Current.Casting;

        /// <summary>A launch from a swing.</summary>
        public static Vector3 Velocity(Vector3 swing, Vector3 viewForward)
        {
            float speed = Mathf.Min(swing.magnitude, T.MaxSwingSpeed);
            float pitch = Mathf.Asin(Mathf.Clamp(swing.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
            return Launch(FlatDirection(swing, 0.01f, viewForward), Mathf.Clamp(pitch + T.Lift, T.MinPitch, T.MaxPitch), speed);
        }

        /// <summary>A desktop launch: there's no swing, so the strength (0–1) sets the speed at a fixed pitch.</summary>
        public static Vector3 DesktopVelocity(float strength, Vector3 viewForward) =>
            Launch(viewForward, T.DesktopPitch, Mathf.Lerp(T.MinSpeed, T.DesktopMaxSpeed, strength));

        private static Vector3 Launch(Vector3 flatDirection, float pitch, float speed) =>
            (flatDirection * Mathf.Cos(pitch * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(pitch * Mathf.Deg2Rad)) * speed;

        /// <summary>The view's direction along the ground.</summary>
        public static Vector3 FlatForward(Quaternion head)
        {
            var forward = head * Vector3.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
        }

        private static Vector3 FlatDirection(Vector3 v, float minLength, Vector3 fallback)
        {
            v.y = 0f;
            return v.magnitude < minLength ? fallback : v.normalized;
        }
    }
}
