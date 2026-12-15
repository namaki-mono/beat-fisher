using System;
using System.Linq;
using BeatFisher.Configuration;
using BeatFisher.Input;
using Libraries.HM.HMLib.VR;
using UnityEngine;
using Zenject;

namespace BeatFisher.Feedback
{
    internal enum HapticKind
    {
        Nibble,   // light tap
        Bite,     // big thump
        Hook,     // firm confirm
        Tug,      // short pulse during the fight
    }

    /// <summary>Controller rumble through the game's haptics manager, with presets per fishing event.</summary>
    internal class Haptics : IInitializable, IDisposable
    {
        private readonly PluginConfig _config;
        private HapticFeedbackManager _manager;
        private HapticPresetSO[] _presets;

        public Haptics(PluginConfig config, [InjectOptional] HapticFeedbackManager manager)
        {
            _config = config;
            _manager = manager;
        }

        public void Initialize()
        {
            _manager = _manager ?? Resources.FindObjectsOfTypeAll<HapticFeedbackManager>().FirstOrDefault();
            if (_manager == null)
                Plugin.Log.Warn("HapticFeedbackManager not found; haptics disabled.");

            _presets = new[]
            {
                Create(0.05f, 0.35f),
                Create(0.25f, 1f),
                Create(0.12f, 0.8f),
                Create(0.04f, 0.5f),
            };
        }

        public void Dispose()
        {
            if (_presets == null) return;
            foreach (var preset in _presets)
                UnityEngine.Object.Destroy(preset);
        }

        public void Play(Hand hand, HapticKind kind)
        {
            if (!_config.HapticsEnabled || _manager == null) return;
            _manager.PlayHapticFeedback(HandInput.Node(hand), _presets[(int)kind]);
        }

        private static HapticPresetSO Create(float duration, float strength)
        {
            var preset = ScriptableObject.CreateInstance<HapticPresetSO>();
            preset._duration = duration;
            preset._strength = strength;
            preset._frequency = 0.5f;
            preset._useAdvancedHapticsOnSupportedPlatforms = false;
            return preset;
        }
    }
}
