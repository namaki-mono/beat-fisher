using BeatFisher.Configuration;
using BeatFisher.Fish;
using BeatFisher.Input;
using BeatFisher.Minigame;
using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Core.Fishing
{
    /// <summary>What the other pieces note down for the debug overlay.</summary>
    internal class FishingTelemetry
    {
        public string LastCast = "-";
        public string LastHook = "-";
        public string LastHookBy = "";
        public float FlickPeak;
        public float IdleFlickPeak;
        public CatchMinigame Minigame;
        public IBarInput BarInput;
    }

    /// <summary>The Developer Mode tools during fishing: the live tuning overlay, and the debug keys T (bar input) and M (forced trait).</summary>
    internal class FishingDebug
    {
        private static readonly Color MessageColor = new Color(0.85f, 0.85f, 0.85f);

        private readonly FishingContext _context;
        private readonly FishingTelemetry _telemetry;
        private readonly FishingWorld _world;
        private readonly PluginConfig _config;
        private readonly ModeRules _mode;
        private readonly DevCheats _cheats;
        private readonly VelocityTracker _liveTip = new VelocityTracker();
        private DebugOverlay _overlay;

        public FishingDebug(FishingContext context, FishingTelemetry telemetry, FishingWorld world, PluginConfig config, ModeRules mode, DevCheats cheats)
        {
            _context = context;
            _telemetry = telemetry;
            _world = world;
            _config = config;
            _mode = mode;
            _cheats = cheats;
        }

        public void Tick()
        {
            HandleInputModeToggle();
            HandleTraitToggle();
            UpdateOverlay();
        }

        private void UpdateOverlay()
        {
            // Created on first use: the game font may not be ready when the menu first loads
            if (_overlay == null)
            {
                if (!_cheats.ShowDebugOverlay) return;
                _overlay = DebugOverlay.Create(_world.Root);
                if (_overlay == null) return;
            }
            _overlay.Show(_cheats.ShowDebugOverlay);
            if (!_cheats.ShowDebugOverlay) return;

            if (_context.RodHand is Hand)
                _liveTip.Sample(_world.Rod.AimTip.position, Time.time, Time.deltaTime);
            var tip = _liveTip.PeakVelocity(Time.time);

            var minigame = _telemetry.Minigame;
            var barInput = _telemetry.BarInput;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("<b>BeatFisher tuning</b>");
            sb.AppendLine($"state <color=#ffd166>{_context.State}</color>   rod {(_context.RodHand is Hand h ? $"{h}{(_context.IsDesktopHand(h) ? " (desktop)" : "")}" : "on stand")}");
            sb.AppendLine($"tip speed {tip.magnitude:F1} m/s   up {tip.y:F1} m/s   <color=#9fb3c8>(0.2 s peak)</color>");
            sb.AppendLine();
            sb.AppendLine($"<color=#9fb3c8>launch</color> {CastPlanner.T.MinSpeed:F1}–{CastPlanner.T.MaxSwingSpeed:F1} m/s");
            sb.AppendLine($"last cast: {_telemetry.LastCast}");
            sb.AppendLine($"<color=#9fb3c8>hook flick ≥</color> {_config.HookFlickSpeed:F1} m/s   <color=#9fb3c8>peak while waiting</color> {(_context.State == FishingState.Waiting ? _telemetry.FlickPeak : _telemetry.IdleFlickPeak):F1}");
            sb.AppendLine($"last hook: {_telemetry.LastHook}");
            if (_context.State == FishingState.Fighting && minigame != null)
            {
                sb.AppendLine();
                if (barInput is TiltBarInput tilt)
                    sb.AppendLine($"tilt {tilt.LastDelta:+0.0;-0.0}° → control {tilt.LastControl:+0.00;-0.00}   <color=#9fb3c8>sens</color> {_config.TiltSensitivity:F1}");
                else
                    sb.AppendLine($"trigger {(barInput.Read() > 0.5f ? "held" : "released")}");
                sb.AppendLine($"fish {minigame.FishPosition:F2}   zone {minigame.ZonePosition:F2}–{minigame.ZonePosition + minigame.ZoneSize:F2}   progress {minigame.Progress:P0}");
            }
            _overlay.SetText(sb.ToString());
        }

        /// <summary>
        /// Debug key M (Developer Mode): force a trait onto every fish (cycles random → none → each trait).
        /// The same setting as Force Trait on the Developer settings tab.
        /// </summary>
        private void HandleTraitToggle()
        {
            if (!_mode.DeveloperMode || !UnityEngine.Input.GetKeyDown(DebugKeys.CycleTrait)) return;
            var at = _world.Rod.Tip.position + Vector3.up * 0.3f;

            var forced = _cheats.ForcedTrait;
            int next = forced == null ? 0 : System.Array.IndexOf(FishTraits.All, forced.Value) + 1;
            _config.ForcedTrait = next >= FishTraits.All.Length ? DevCheats.RandomOption
                : FishTraits.All[next] == FishTrait.None ? DevCheats.NoTraitOption : FishTraits.All[next].ToString();
            Plugin.Log.Info($"Forced fish trait: {_config.ForcedTrait}.");
            FloatingText.Spawn(_world.Root, at, $"Traits: {_config.ForcedTrait}", MessageColor, 0.6f);

            if (_context.State == FishingState.Waiting && _context.CurrentFish != null)
            {
                _cheats.ApplyForcedTrait(_context.CurrentFish);
                _world.TraitTell.Begin(_context.CurrentFish.Profile.Trait);
            }
        }

        /// <summary>Debug key T: switch between tilt and trigger bar input.</summary>
        private void HandleInputModeToggle()
        {
            if (!_mode.DeveloperMode || !UnityEngine.Input.GetKeyDown(DebugKeys.ToggleBarInput)) return;
            _config.InputMode = _config.InputMode == BarInputMode.Tilt ? BarInputMode.Trigger : BarInputMode.Tilt;
            Plugin.Log.Info($"Catch bar input: {_config.InputMode} (applies from the next fight).");
            var at = _world.Rod.Tip.position + Vector3.up * 0.3f;
            FloatingText.Spawn(_world.Root, at, $"Input: {_config.InputMode}", MessageColor, 0.6f);
        }
    }
}
