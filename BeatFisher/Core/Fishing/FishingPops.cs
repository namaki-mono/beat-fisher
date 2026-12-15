using UnityEngine;

namespace BeatFisher.Core.Fishing
{
    /// <summary>The colors the fishing pops share.</summary>
    internal static class FishingPops
    {
        public static readonly Color Hooked = new Color(1f, 0.85f, 0.2f);
        public static readonly Color Spooked = new Color(0.7f, 0.85f, 1f);
        public static readonly Color Missed = new Color(0.85f, 0.85f, 0.85f);

        /// <summary>Text in a color, as rich text.</summary>
        public static string Colored(string text, Color color) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";
    }
}
