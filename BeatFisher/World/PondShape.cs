using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>The Pond Size setting's ids: Full (default), Standard (about half) and Mini (a small oval, no dock).</summary>
    internal static class PondSize
    {
        public const string Full = "full";
        public const string Standard = "standard";
        public const string Mini = "mini";
        public static readonly string[] All = { Full, Standard, Mini };

        /// <summary>A saved id, or Full for anything unknown.</summary>
        public static string Parse(string id) => id == Standard || id == Mini ? id : Full;
    }

    /// <summary>The lake's ellipse for a Pond Size: where it sits, how big it is, and whether the dock is there.</summary>
    internal readonly struct PondShape
    {
        public readonly string Size;
        public readonly Vector3 Center;
        public readonly float RadiusX;
        public readonly float RadiusZ;
        /// <summary>How wide the sand rim around the water is.</summary>
        public readonly float ShoreWidth;

        // Full: the original lake (near shore at z = 1.5, far shore at 23.5). Standard keeps the near shore where the dock
        // meets it. Mini sits a short cast out (water from z = 2.1 to 5.1, under the menu panels at z ≈ 4.35), moved by the Pond X / Z settings.
        private static readonly Vector3 MiniCenter = new Vector3(0f, 0f, 3.6f);
        // A thin rim, so most of the small footprint (2.2 × 1.7 m out to the sand's edge) is water
        private const float MiniRadiusX = 2f;
        private const float MiniRadiusZ = 1.5f;
        private const float MiniShoreWidth = 0.2f;
        private const float ShoreWidthDefault = 0.8f;

        private PondShape(string size, Vector3 center, float radiusX, float radiusZ, float shoreWidth = ShoreWidthDefault)
        {
            Size = size;
            Center = center;
            RadiusX = radiusX;
            RadiusZ = radiusZ;
            ShoreWidth = shoreWidth;
        }

        public bool IsMini => Size == PondSize.Mini;
        /// <summary>The dock (and what stands on it: the pier sign, decorations, rod container) is left out of Mini.</summary>
        public bool HasDock => !IsMini;

        public static PondShape For(string size, float miniX, float miniZ)
        {
            switch (PondSize.Parse(size))
            {
                case PondSize.Standard: return new PondShape(PondSize.Standard, new Vector3(0f, 0f, 7f), 8f, 5.5f);
                case PondSize.Mini: return new PondShape(PondSize.Mini, MiniCenter + new Vector3(miniX, 0f, miniZ), MiniRadiusX, MiniRadiusZ, MiniShoreWidth);
                default: return Full;
            }
        }

        public static readonly PondShape Full = new PondShape(PondSize.Full, new Vector3(0f, 0f, 12.5f), 16f, 11f);

        /// <summary>The same size and radii, only moved (Mini's X / Z sliders).</summary>
        public bool SameExceptCenter(PondShape other) => Size == other.Size && RadiusX == other.RadiusX && RadiusZ == other.RadiusZ;
    }
}
