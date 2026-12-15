using BeatFisher.Fish;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>A static, upright display copy of a rod type (for the rod container): handle, reel, blank and tip bead in its colors.</summary>
    internal static class RodDisplay
    {
        public const float Length = 1f;
        private const float HandleLength = 0.2f;

        /// <summary>Builds the rod standing on its butt at the origin of a new child of <paramref name="parent"/>, reel toward -Z.</summary>
        public static Transform Build(Transform parent, RodType rod)
        {
            var root = new GameObject($"Display_{rod.Id}").transform;
            root.SetParent(parent, false);
            float thick = rod.Thickness;
            float handleRadius = 0.032f * Mathf.Sqrt(thick);
            MeshUtil.Part(PrimitiveType.Cylinder, root, new Vector3(0f, HandleLength / 2f, 0f), Vector3.zero,
                new Vector3(handleRadius, HandleLength / 2f, handleRadius), rod.Handle, "Handle");
            MeshUtil.Part(PrimitiveType.Sphere, root, new Vector3(0f, HandleLength * 0.75f, -0.035f), Vector3.zero,
                new Vector3(0.045f, 0.06f, 0.06f), rod.Reel, "Reel");
            float blank = Length - HandleLength;
            MeshUtil.Part(PrimitiveType.Cylinder, root, new Vector3(0f, HandleLength + blank / 2f, 0f), Vector3.zero,
                new Vector3(0.011f * thick, blank / 2f, 0.011f * thick), rod.Blank, "Blank");
            MeshUtil.Part(PrimitiveType.Sphere, root, new Vector3(0f, Length, 0f), Vector3.zero, Vector3.one * 0.02f, Color.white, "TipBead");

            // Guides on the reel's side, smaller toward the tip, and the line from the reel through them to the tip bead.
            // Built once in local space, so it rides the container's lift and wobble for free
            var points = new Vector3[GuideHeights.Length + 2];
            points[0] = new Vector3(0f, HandleLength * 0.75f + 0.03f, -0.05f);   // off the top of the reel
            for (int g = 0; g < GuideHeights.Length; g++)
            {
                float size = Mathf.Lerp(0.014f, 0.008f, g / (GuideHeights.Length - 1f)) * thick;
                var eye = RodGuides.Guide(root, new Vector3(0f, GuideHeights[g], 0f), Vector3.back, Vector3.up, size);
                points[g + 1] = eye.localPosition;
            }
            points[points.Length - 1] = new Vector3(0f, Length, 0f);

            var line = RodGuides.Line(new GameObject("RodLine"), LineWidth, false);
            line.transform.SetParent(root, false);
            line.positionCount = (points.Length - 1) * LinePointsPerSpan + 1;
            int n = 0;
            for (int s = 0; s < points.Length - 1; s++)
            {
                // A hair of outward bow between guides
                var bow = Vector3.back * (Vector3.Distance(points[s], points[s + 1]) * 0.02f);
                for (int k = 0; k < LinePointsPerSpan; k++)
                    line.SetPosition(n++, RodGuides.Span(points[s], points[s + 1], bow, k / (float)LinePointsPerSpan));
            }
            line.SetPosition(n, points[points.Length - 1]);
            return root;
        }

        private static readonly float[] GuideHeights = { 0.36f, 0.52f, 0.68f, 0.84f };
        private const float LineWidth = 0.003f;
        private const int LinePointsPerSpan = 4;
    }
}
