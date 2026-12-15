using UnityEngine;

namespace BeatFisher.Input
{
    /// <summary>
    /// Keyboard shortcuts for desktop (fpfc) testing, all in one place so clashes with other mods are easy to fix.
    /// Avoid G: it toggles fpfc.
    /// </summary>
    internal static class DebugKeys
    {
        /// <summary>Acts as the right hand's grip: grab the rod from anywhere / put it back.</summary>
        public const KeyCode Grip = KeyCode.R;
        /// <summary>Acts as the right hand's trigger: charge/release a cast, hook, reel, trigger-mode catch bar.</summary>
        public const KeyCode Trigger = KeyCode.Space;
        /// <summary>Quick cast toward the view at medium power (Developer Mode).</summary>
        public const KeyCode QuickCast = KeyCode.C;
        /// <summary>Toggle the desktop hand (stand-in right hand that follows the view).</summary>
        public const KeyCode DesktopHand = KeyCode.H;
        /// <summary>Switch the catch bar between tilt and trigger input (Developer Mode).</summary>
        public const KeyCode ToggleBarInput = KeyCode.T;
        /// <summary>Force a trait onto every fish (Developer Mode, Free Play): random → none → Teleporting → … → random.</summary>
        public const KeyCode CycleTrait = KeyCode.M;
    }
}
