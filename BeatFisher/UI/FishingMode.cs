using System;
using System.Linq;
using UnityEngine;
using Zenject;

namespace BeatFisher.UI
{
    /// <summary>
    /// Fades the menu panels out while the rod is in hand (and stops them catching the pointer) so the lake is
    /// unobstructed. The panels stay alive underneath, so nothing in the menu is disturbed.
    /// </summary>
    internal class FishingMode : ITickable, IDisposable
    {
        private const float FadeSpeed = 4f;   // alpha per second

        private CanvasGroup _panels;
        private float _targetAlpha = 1f;

        public bool Active { get; private set; }
        /// <summary>Raised when fishing mode turns on (panels hidden) or off.</summary>
        public event Action ActiveChanged;

        /// <summary>Hides the panels.</summary>
        public void Enter()
        {
            if (Active || !EnsurePanels()) return;
            Active = true;
            _targetAlpha = 0f;
            _panels.interactable = false;
            _panels.blocksRaycasts = false;
            Plugin.Log.Info("Fishing mode on: menu panels hidden.");
            ActiveChanged?.Invoke();
        }

        public void Exit()
        {
            if (!Active) return;
            Active = false;
            _targetAlpha = 1f;
            if (_panels != null)
            {
                _panels.interactable = true;
                _panels.blocksRaycasts = true;
            }
            Plugin.Log.Info("Fishing mode off: menu panels restored.");
            ActiveChanged?.Invoke();
        }

        public void Tick()
        {
            if (_panels == null) return;
            if (!Mathf.Approximately(_panels.alpha, _targetAlpha))
                _panels.alpha = Mathf.MoveTowards(_panels.alpha, _targetAlpha, FadeSpeed * Time.deltaTime);
        }

        public void Dispose()
        {
            // Never leave the menu invisible
            if (_panels != null)
            {
                _panels.alpha = 1f;
                _panels.interactable = true;
                _panels.blocksRaycasts = true;
            }
        }

        private bool EnsurePanels()
        {
            if (_panels != null) return true;
            var container = Resources.FindObjectsOfTypeAll<Transform>()
                .FirstOrDefault(t => t.name == "ScreenContainer" && t.gameObject.scene.IsValid() && t.parent != null && t.parent.name == "ScreenSystem");
            if (container == null)
            {
                Plugin.Log.Warn("Couldn't find the menu's ScreenContainer; fishing mode unavailable.");
                return false;
            }
            _panels = container.GetComponent<CanvasGroup>();
            if (_panels == null)
                _panels = container.gameObject.AddComponent<CanvasGroup>();
            return true;
        }
    }
}
