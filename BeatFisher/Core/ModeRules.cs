using System;
using BeatFisher.Configuration;

namespace BeatFisher.Core
{
    /// <summary>
    /// Which game mode applies right now. Career earns XP and unlocks things; Free Play (Developer Mode only) has everything,
    /// its own journal and playlist, and earns nothing. This depends on nothing but the config, so the journal, the playlist and
    /// the angler can all ask it.
    /// </summary>
    internal class ModeRules
    {
        private readonly PluginConfig _config;

        public ModeRules(PluginConfig config) => _config = config;

        /// <summary>A debug mode: without Developer Mode a saved Free Play setting is ignored, so no player gets stuck in it.</summary>
        public bool IsFreePlay => DeveloperMode && _config.Mode == GameMode.FreePlay;
        /// <summary>Whether XP is paid.</summary>
        public bool EarnsProgress => !IsFreePlay;
        /// <summary>Developer tools: cheats, the debug overlay and debug keys (config file only).</summary>
        public bool DeveloperMode => _config.DeveloperMode;

        /// <summary>Raised after the mode changes (the journal and playlist switch with it).</summary>
        public event Action ModeChanged;
        /// <summary>Raised when the mode or the cheats change which fish should be in the pond.</summary>
        public event Action PondChanged;

        public void SetMode(GameMode mode)
        {
            if (_config.Mode == mode) return;
            _config.Mode = mode;
            Plugin.Log.Info($"Game mode: {mode}.");
            ModeChanged?.Invoke();
            PondChanged?.Invoke();
        }

        public void NotifyPondChanged() => PondChanged?.Invoke();
    }
}
