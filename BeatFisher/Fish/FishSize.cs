using BeatFisher.Content;
using UnityEngine;

namespace BeatFisher.Fish
{
    /// <summary>How a fish's weight shows up: model scale and a color tier for its weight label.</summary>
    internal static class FishSize
    {
        private const float LightKg = 1f;
        private const float HeavyKg = 6.5f;
        private const float GiantKg = 40f;
        private const float LightScale = 0.7f;
        private const float HeavyScale = 1.6f;
        private const float GiantScale = 2.5f;

        /// <summary>
        /// Model scale: a 1 kg tiddler is 0.7x and a 6.5 kg whopper 1.6x, then growth slows
        /// toward the largest fish, 2.5x at 40 kg (about 1.9x at 13 kg, 2.2x at 20 kg).
        /// </summary>
        public static float ModelScale(float kg)
        {
            if (kg <= HeavyKg) return Mathf.Lerp(LightScale, HeavyScale, Mathf.InverseLerp(LightKg, HeavyKg, kg));
            return Mathf.Lerp(HeavyScale, GiantScale, Mathf.Log(kg / HeavyKg) / Mathf.Log(GiantKg / HeavyKg));
        }

        /// <summary>Weight text with a color.</summary>
        public static string Label(float kg)
        {
            string color = kg < 2f ? "#9fd8ff" : kg < 3.5f ? "#8be08a" : kg < 5f ? "#ffd166" : kg < 10f ? "#ff9f43" : kg < 20f ? "#ff6b6b" : "#d98cff";
            return $"<color={color}>{Loc.Kg(kg)}</color>";
        }
    }
}
