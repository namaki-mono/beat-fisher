using BeatFisher.Core;
using BeatFisher.Input;
using SiraUtil.Affinity;
using VRUIControls;

namespace BeatFisher.Patches
{
    /// <summary>
    /// While the rod is held, keeps the other hand as the active menu pointer so the rod hand
    /// (whose trigger casts and reels) never shows a laser or clicks UI.
    /// VRPointer switches hands on a fresh trigger press in LateUpdate; we suppress that edge for the rod hand.
    /// </summary>
    internal class VRPointerPatch : IAffinity
    {
        private readonly FishingSession _session;

        public VRPointerPatch(FishingSession session)
        {
            _session = session;
        }

        [AffinityPrefix]
        [AffinityPatch(typeof(VRPointer), nameof(VRPointer.LateUpdate))]
        private void Prefix(VRPointer __instance)
        {
            // The desktop stand-in hand isn't a real controller: leave the (mouse) pointer alone
            if (_session.RodHand is not Hand rodHand || _session.RodOnDesktopHand) return;

            if (rodHand == Hand.Right)
            {
                __instance._rightControllerWasReleased = false;
                if (__instance._lastSelectedControllerWasRight && __instance._leftVRController.active)
                {
                    __instance.HideLaserPointersAndCursors();
                    __instance.SelectLeftController();
                }
            }
            else
            {
                __instance._leftControllerWasReleased = false;
                if (!__instance._lastSelectedControllerWasRight && __instance._rightVRController.active)
                {
                    __instance.HideLaserPointersAndCursors();
                    __instance.SelectRightController();
                }
            }
        }
    }
}
