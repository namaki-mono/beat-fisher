// Just enough of UnityEngine for the catalogs that still touch them, so tests and tools can compile the real
// catalogs. Keep this minimal: nothing here should let real Unity logic compile into the tests.
namespace UnityEngine
{
    internal struct Color
    {
        public float r, g, b, a;

        public Color(float r, float g, float b, float a = 1f)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = a;
        }

        public static Color white => new Color(1f, 1f, 1f);
    }

    internal static class ColorUtility
    {
        public static string ToHtmlStringRGB(Color c) => $"{Byte(c.r):X2}{Byte(c.g):X2}{Byte(c.b):X2}";

        public static bool TryParseHtmlString(string hex, out Color color)
        {
            color = default;
            if (hex == null || hex.Length != 7 || hex[0] != '#' || !int.TryParse(hex.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out int rgb)) return false;
            color = new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
            return true;
        }

        private static int Byte(float v) => System.Math.Max(0, System.Math.Min(255, (int)System.Math.Round(v * 255f)));
    }
}

