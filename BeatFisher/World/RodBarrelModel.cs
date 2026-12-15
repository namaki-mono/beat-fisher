using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>A wooden rod barrel: the lid flips back and the rods rise out of it in a little fan; closed, they sink back in.</summary>
    internal class RodBarrelModel : RodHolderModel
    {
        private const float Height = 0.55f;
        private const float Radius = 0.21f;
        private const float LidOpenAngle = 110f;
        // How far the rods sink when the barrel closes, so they fit under the lid
        private const float Sink = 0.5f;
        private const float FanDegrees = 7f;
        private const float ButtY = 0.04f;

        private static readonly Color Wood = new Color(0.62f, 0.42f, 0.24f);
        private static readonly Color Stave = new Color(0.56f, 0.37f, 0.21f);
        private static readonly Color Hoop = new Color(0.3f, 0.27f, 0.27f);
        private static readonly Color Inside = new Color(0.22f, 0.14f, 0.08f);

        private Transform _lid;

        // Beside the barrel, to its right as the player sees it, at about chest height (it stays put open or closed)
        public override Vector3 PanelOffset(bool open) => new Vector3(Radius + 0.27f, 0.95f, -0.05f);
        public override Vector2 HitSize => new Vector2(Radius * 200f + 4f, Height * 100f + 6f);
        public override Vector3 HitOffset => new Vector3(0f, Height / 2f, -Radius - 0.04f);

        protected override void BuildBody()
        {
            var t = transform;
            // Bulging body: narrower bottom and top sections around a wider middle, with two dark hoops
            float lower = Height * 0.32f, middle = Height * 0.36f, upper = Height - lower - middle;
            MeshUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, lower / 2f, 0f), Vector3.zero, new Vector3(Radius * 1.8f, lower / 2f, Radius * 1.8f), Stave, "Bottom");
            MeshUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, lower + middle / 2f, 0f), Vector3.zero, new Vector3(Radius * 2f, middle / 2f, Radius * 2f), Wood, "Middle");
            MeshUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, Height - upper / 2f, 0f), Vector3.zero, new Vector3(Radius * 1.8f, upper / 2f, Radius * 1.8f), Stave, "Top");
            foreach (float y in new[] { lower, lower + middle })
                MeshUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, y, 0f), Vector3.zero, new Vector3(Radius * 2.06f, 0.014f, Radius * 2.06f), Hoop, "Hoop");
            MeshUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, Height - 0.02f, 0f), Vector3.zero, new Vector3(Radius * 1.86f, 0.02f, Radius * 1.86f), Hoop, "Rim");
            // The dark inside, seen when the lid is open
            MeshUtil.Part(PrimitiveType.Cylinder, t, new Vector3(0f, Height + 0.001f, 0f), Vector3.zero, new Vector3(Radius * 1.7f, 0.002f, Radius * 1.7f), Inside, "Inside");

            // Lid hinged at the back; the disc extends forward (-Z) from the hinge
            _lid = Pivot("Lid", new Vector3(0f, Height + 0.004f, Radius * 0.9f));
            MeshUtil.Part(PrimitiveType.Cylinder, _lid, new Vector3(0f, 0.015f, -Radius * 0.9f), Vector3.zero, new Vector3(Radius * 1.9f, 0.015f, Radius * 1.9f), Wood, "Disc");
            MeshUtil.Part(PrimitiveType.Cube, _lid, new Vector3(0f, 0.04f, -Radius * 0.9f), Vector3.zero, new Vector3(0.1f, 0.02f, 0.03f), Hoop, "Handle");
        }

        protected override void ApplyOpen(float open) => _lid.localEulerAngles = new Vector3(LidOpenAngle * open, 0f, 0f);

        protected override void SlotPose(int index, int count, float open, out Vector3 position, out Quaternion rotation)
        {
            // A shallow arc: the middle rods stand at the back, the outer ones further forward and leaning out (only once
            // they're up out of the barrel). The lean pivots where the rod crosses the rim, so the part inside the barrel
            // tips inward instead of poking through its sides.
            float u = count > 1 ? index / (count - 1f) * 2f - 1f : 0f;   // -1 .. 1
            var upright = new Vector3(u * Radius * 0.55f, ButtY - Sink * (1f - open), 0.04f - 0.08f * u * u);
            rotation = Quaternion.Euler(0f, 0f, -u * FanDegrees * open);
            float toRim = Height - ButtY;
            position = upright + Vector3.up * toRim - rotation * Vector3.up * toRim;
        }
    }
}
