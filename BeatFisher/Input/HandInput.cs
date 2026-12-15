using UnityEngine;
using UnityEngine.XR;
using SiraUtil.Tools.FPFC;
using Zenject;
using XRInputDevices = UnityEngine.XR.InputDevices;

namespace BeatFisher.Input
{
    internal enum Hand { Left, Right }

    /// <summary>
    /// Per-hand controller pose, trigger and grip with press/release edges.
    /// Call <see cref="Update"/> once per frame before reading.
    /// Desktop (fpfc) debug keys (see <see cref="DebugKeys"/>) act as the right hand,
    /// and can toggle a desktop hand (a stand-in right hand that follows the view).
    /// </summary>
    internal class HandInput : IInitializable
    {
        private const float PressThreshold = 0.7f;
        private const float ReleaseThreshold = 0.4f;

        private MenuPlayerController _player;
        private readonly bool[] _gripHeld = new bool[2];
        private readonly bool[] _gripDown = new bool[2];
        private readonly bool[] _triggerHeld = new bool[2];
        private readonly bool[] _triggerDown = new bool[2];
        private readonly bool[] _triggerUp = new bool[2];

        public void Initialize()
        {
            _player = Object.FindObjectOfType<MenuPlayerController>();
            if (_player == null)
                Plugin.Log.Error("MenuPlayerController not found; fishing input disabled.");
        }

        public bool Ready => _player != null;

        public VRController Controller(Hand hand) => hand == Hand.Left ? _player.leftController : _player.rightController;
        public Vector3 HeadPosition => _player.headPos;
        public Quaternion HeadRotation => _player.headRot;

        public static XRNode Node(Hand hand) => hand == Hand.Left ? XRNode.LeftHand : XRNode.RightHand;

        // The base game's default saber colors, for when the player hasn't overridden them
        private static readonly Color DefaultLeftSaber = new Color(0.784f, 0.078f, 0.078f);
        private static readonly Color DefaultRightSaber = new Color(0.157f, 0.557f, 0.824f);

        [Inject] private readonly PlayerDataModel _playerData = null;

        /// <summary>The player's saber color for this hand (left = saber A, right = saber B).</summary>
        public Color SaberColor(Hand hand)
        {
            var scheme = _playerData?.playerData?.colorSchemesSettings?.GetOverrideColorScheme();
            if (scheme == null) return hand == Hand.Left ? DefaultLeftSaber : DefaultRightSaber;
            return hand == Hand.Left ? scheme.saberAColor : scheme.saberBColor;
        }

        private bool? _desktopHandOverride;

        /// <summary>
        /// Whether the right hand should be simulated from the head pose. On automatically in fpfc, where the game
        /// parks the controller near the floor; H toggles it manually. Not keyed on the controller's tracking: in VR
        /// that can drop out for a moment (e.g. right as the rod is grabbed) and the rod would stick to the head.
        /// </summary>
        public bool UseDesktopHand => _desktopHandOverride ?? (_fpfc?.Enabled ?? !Controller(Hand.Right).poseValid);

        [InjectOptional] private readonly IFPFCSettings _fpfc = null;

        public bool GripDown(Hand hand) => _gripDown[(int)hand];
        public bool TriggerHeld(Hand hand) => _triggerHeld[(int)hand];
        public bool TriggerDown(Hand hand) => _triggerDown[(int)hand];
        public bool TriggerUp(Hand hand) => _triggerUp[(int)hand];
        public float TriggerValue(Hand hand) => Mathf.Max(Controller(hand).triggerValue, DebugTrigger(hand));

        public void Update()
        {
            if (!Ready) return;
            if (UnityEngine.Input.GetKeyDown(DebugKeys.DesktopHand))
            {
                _desktopHandOverride = !UseDesktopHand;
                Plugin.Log.Info($"Desktop hand {(_desktopHandOverride.Value ? "on" : "off")}.");
            }

            for (int i = 0; i < 2; i++)
            {
                var hand = (Hand)i;
                UpdateButton(GripValue(hand), _gripHeld, _gripDown, null, i);
                UpdateButton(TriggerValue(hand), _triggerHeld, _triggerDown, _triggerUp, i);
            }
        }

        private static void UpdateButton(float value, bool[] held, bool[] down, bool[] up, int i)
        {
            bool wasHeld = held[i];
            held[i] = wasHeld ? value > ReleaseThreshold : value > PressThreshold;
            down[i] = held[i] && !wasHeld;
            if (up != null) up[i] = !held[i] && wasHeld;
        }

        private static float GripValue(Hand hand)
        {
            float value = 0f;
            var device = XRInputDevices.GetDeviceAtXRNode(Node(hand));
            if (device.isValid && device.TryGetFeatureValue(CommonUsages.grip, out float grip))
                value = grip;
            if (hand == Hand.Right && UnityEngine.Input.GetKey(DebugKeys.Grip))
                value = 1f;
            return value;
        }

        private static float DebugTrigger(Hand hand) =>
            hand == Hand.Right && UnityEngine.Input.GetKey(DebugKeys.Trigger) ? 1f : 0f;
    }
}
