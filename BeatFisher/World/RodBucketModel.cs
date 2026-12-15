using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// A galvanized metal bucket with a wire handle: opening it swings the handle down to the back and the rods rise out
    /// of it in a little fan; closed, the handle stands up and the rods sink back in.
    /// </summary>
    internal class RodBucketModel : RodHolderModel
    {
        private const float Height = 0.42f;
        private const float TopRadius = 0.18f;
        private const float BottomRadius = 0.15f;
        private const int Rings = 4;
        private const float HandleSwing = 100f;
        private const int HandleSegments = 9;
        // How far the rods sink when the bucket closes
        private const float Sink = 0.62f;
        private const float FanDegrees = 7f;
        private const float ButtY = 0.03f;

        private static readonly Color Galvanized = new Color(0.66f, 0.69f, 0.72f);
        private static readonly Color Ridge = new Color(0.52f, 0.55f, 0.59f);
        private static readonly Color Inside = new Color(0.25f, 0.27f, 0.3f);
        private static readonly Color Wire = new Color(0.35f, 0.36f, 0.38f);

        private Transform _handle;

        // Beside the bucket, to its right as the player sees it (it stays put open or closed)
        public override Vector3 PanelOffset(bool open) => new Vector3(TopRadius + 0.3f, 0.95f, -0.05f);
        public override Vector2 HitSize => new Vector2(TopRadius * 200f + 4f, Height * 100f + 6f);
        public override Vector3 HitOffset => new Vector3(0f, Height / 2f, -TopRadius - 0.04f);

        protected override void BuildBody()
        {
            var t = transform;
            // A slight taper from stacked rings, two pressed ridges and a rolled rim
            float ring = Height / Rings;
            for (int i = 0; i < Rings; i++)
            {
                float r = Mathf.Lerp(BottomRadius, TopRadius, (i + 0.5f) / Rings);
                MeshUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, ring * (i + 0.5f), 0f), Vector3.zero, new Vector3(r * 2f, ring / 2f, r * 2f), Galvanized, "Ring");
            }
            foreach (float y in new[] { Height * 0.3f, Height * 0.7f })
            {
                float r = Mathf.Lerp(BottomRadius, TopRadius, y / Height) + 0.004f;
                MeshUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, y, 0f), Vector3.zero, new Vector3(r * 2f, 0.006f, r * 2f), Ridge, "Ridge");
            }
            MeshUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, Height, 0f), Vector3.zero, new Vector3(TopRadius * 2.08f, 0.01f, TopRadius * 2.08f), Ridge, "Rim");
            MeshUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, Height + 0.011f, 0f), Vector3.zero, new Vector3(TopRadius * 1.9f, 0.002f, TopRadius * 1.9f), Inside, "Inside");

            // Ears on both sides, and the wire handle hinged between them: an arc of short segments over the top
            float earY = Height - 0.04f;
            foreach (float x in new[] { -1f, 1f })
                MeshUtil.Part(PrimitiveType.Sphere, t, new Vector3(x * (TopRadius + 0.006f), earY, 0f), Vector3.zero, new Vector3(0.02f, 0.03f, 0.03f), Ridge, "Ear");
            _handle = Pivot("Handle", new Vector3(0f, earY, 0f));
            float arc = TopRadius + 0.012f;
            for (int i = 0; i < HandleSegments; i++)
            {
                float a0 = Mathf.PI * i / HandleSegments, a1 = Mathf.PI * (i + 1) / HandleSegments;
                var p0 = new Vector3(Mathf.Cos(a0) * arc, Mathf.Sin(a0) * arc, 0f);
                var p1 = new Vector3(Mathf.Cos(a1) * arc, Mathf.Sin(a1) * arc, 0f);
                var mid = (p0 + p1) / 2f;
                var along = p1 - p0;
                MeshUtil.Part(PrimitiveType.Cylinder, _handle, mid, Quaternion.FromToRotation(Vector3.up, along).eulerAngles,
                    new Vector3(0.008f, along.magnitude / 2f + 0.002f, 0.008f), Wire, "Wire");
            }
            // A wooden grip at the top of the arc
            MeshUtil.Part(PrimitiveType.Cylinder, _handle, new Vector3(0f, arc, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.022f, 0.05f, 0.022f),
                new Color(0.62f, 0.42f, 0.24f), "Grip");
        }

        // The handle swings down behind the bucket as it opens
        protected override void ApplyOpen(float open) => _handle.localEulerAngles = new Vector3(HandleSwing * open, 0f, 0f);

        protected override void SlotPose(int index, int count, float open, out Vector3 position, out Quaternion rotation)
        {
            // Like the barrel: a shallow arc, the outer rods leaning out once they're up, pivoting where they cross the rim
            float u = count > 1 ? index / (count - 1f) * 2f - 1f : 0f;   // -1 .. 1
            var upright = new Vector3(u * TopRadius * 0.55f, ButtY - Sink * (1f - open), 0.03f - 0.06f * u * u);
            rotation = Quaternion.Euler(0f, 0f, -u * FanDegrees * open);
            float toRim = Height - ButtY;
            position = upright + Vector3.up * toRim - rotation * Vector3.up * toRim;
        }
    }
}
