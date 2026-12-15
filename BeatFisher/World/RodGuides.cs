using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>The line guides on a rod (little eyelets the line runs through) and the line's look, shared by the held rod and the display rods.</summary>
    internal static class RodGuides
    {
        public static readonly Color Metal = new Color(0.55f, 0.58f, 0.62f);
        private static readonly Color LineTint = new Color(0.95f, 0.95f, 0.95f, 0.9f);

        /// <summary>
        /// Builds a guide on the blank: a short post sticking out toward <paramref name="side"/> and a flattened eye at its end,
        /// thin along <paramref name="along"/> (the blank's direction). Returns the eye, where the line passes.
        /// </summary>
        public static Transform Guide(Transform parent, Vector3 localPos, Vector3 side, Vector3 along, float size)
        {
            MeshUtil.Part(PrimitiveType.Cylinder, parent, localPos + side * (size * 0.5f), Quaternion.FromToRotation(Vector3.up, side).eulerAngles,
                new Vector3(size * 0.22f, size * 0.5f, size * 0.22f), Metal, "GuidePost");
            var eye = MeshUtil.Part(PrimitiveType.Sphere, parent, localPos + side * (size * 1.3f), Quaternion.LookRotation(along, side).eulerAngles,
                new Vector3(size * 0.9f, size * 0.9f, size * 0.3f), Metal, "GuideEye").transform;
            return eye;
        }

        /// <summary>A LineRenderer dressed like the fishing line.</summary>
        public static LineRenderer Line(GameObject go, float width, bool worldSpace)
        {
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = worldSpace;
            line.widthMultiplier = width;
            line.numCapVertices = 0;
            line.sharedMaterial = MaterialFactory.Transparent();
            line.startColor = line.endColor = Color.white;
            Tint(line, LineTint);
            return line;
        }

        /// <summary>Colors a fishing line (the line cosmetic), a little see-through like the plain one.</summary>
        public static void Tint(LineRenderer line, Color color)
        {
            color.a = LineTint.a;
            var block = new MaterialPropertyBlock();
            block.SetColor(MaterialFactory.TransparentTintId, color);
            line.SetPropertyBlock(block);
        }

        /// <summary>Quadratic Bezier from <paramref name="a"/> to <paramref name="b"/> bowed by <paramref name="bow"/> at its middle.</summary>
        public static Vector3 Span(Vector3 a, Vector3 b, Vector3 bow, float t) =>
            (1 - t) * (1 - t) * a + 2 * (1 - t) * t * ((a + b) * 0.5f + bow) + t * t * b;
    }
}
