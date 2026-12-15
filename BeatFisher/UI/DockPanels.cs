using System;
using BeatSaberMarkupLanguage.FloatingScreen;
using UnityEngine;
using UnityEngine.UI;

namespace BeatFisher.UI
{
    /// <summary>What the dock's browse-and-pick pieces (tackle box, rod container) share.</summary>
    internal static class DockPanels
    {
        /// <summary>An invisible click target over a model.</summary>
        public static FloatingScreen CreateHitScreen(string name, Vector2 size, Vector3 position, Quaternion rotation, float scale, Action onClick)
        {
            var screen = FloatingScreen.CreateFloatingScreen(size, false, position, rotation);
            screen.name = name;
            screen.transform.localScale = Vector3.one * scale;
            var hit = new GameObject("ClickArea", typeof(RectTransform));
            var rect = (RectTransform)hit.transform;
            rect.SetParent(screen.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            hit.AddComponent<Image>().color = Color.clear;   // invisible, but still a raycast target
            hit.AddComponent<Button>().onClick.AddListener(() => onClick());
            return screen;
        }

        /// <summary>Shows or hides a piece's screens with the world (hidden when BeatFisher is switched off).</summary>
        public static void FollowWorld(Transform worldRoot, params FloatingScreen[] screens) => FollowWorld(worldRoot, true, screens);

        /// <summary>Same, but also hidden while <paramref name="shown"/> is false (e.g. the rod container in the Mini pond).</summary>
        public static void FollowWorld(Transform worldRoot, bool shown, params FloatingScreen[] screens)
        {
            bool visible = shown && worldRoot.gameObject.activeInHierarchy;
            foreach (var screen in screens)
                if (screen != null && screen.gameObject.activeSelf != visible)
                    screen.gameObject.SetActive(visible);
        }

        /// <summary>The next index in a list that wraps around.</summary>
        public static int Cycle(int index, int step, int count) => ((Math.Max(0, index) + step) % count + count) % count;
    }
}
