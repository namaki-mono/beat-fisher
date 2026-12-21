using System;
using BeatFisher.Configuration;
using BeatFisher.Core;
using BeatFisher.Input;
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
        private readonly DiContainer _container;
        private GameCompat.HapticsPlayer _player;
        private ScriptableObject[] _presets;

        public Haptics(PluginConfig config, DiContainer container)
        {
            _config = config;
            _container = container;
        }

        public void Initialize()
        {
            _player = GameCompat.HapticsPlayer.Find(_container);
            if (_player == null) return;

            _presets = new[]
            {
                _player.CreatePreset(0.05f, 0.35f),
                _player.CreatePreset(0.25f, 1f),
                _player.CreatePreset(0.12f, 0.8f),
                _player.CreatePreset(0.04f, 0.5f),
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
            if (!_config.HapticsEnabled || _player == null) return;
            _player.Play(HandInput.Node(hand), _presets[(int)kind]);
        }
    }
}
