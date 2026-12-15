using BeatFisher.Content;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// A slatted wooden crate stenciled "FISH": the slatted lid slides back and tips off, and the rods rise out of it in a
    /// row; closed, they sink back in under the lid.
    /// </summary>
    internal class RodCrateModel : RodHolderModel
    {
        private const float Width = 0.44f;
        private const float Height = 0.5f;
        private const float Depth = 0.3f;
        private const int Planks = 4;
        private const float PlankGap = 0.022f;
        private const float SlotSpacing = 0.062f;
        // How far the rods sink when the crate closes, so they fit under the lid
        private const float Sink = 0.55f;
        private const float ButtY = 0.03f;
        private const float LidSlide = 0.85f;   // of the crate's depth
        private const float LidTip = 20f;

        private static readonly Color Wood = new Color(0.78f, 0.62f, 0.4f);
        private static readonly Color Post = new Color(0.6f, 0.45f, 0.27f);
        private static readonly Color Inside = new Color(0.22f, 0.15f, 0.08f);
        private static readonly Color Stencil = new Color(0.22f, 0.14f, 0.07f);

        private Transform _lid;
        private Vector3 _lidClosed;

        // Beside the crate, to its right as the player sees it (it stays put open or closed)
        public override Vector3 PanelOffset(bool open) => new Vector3(Width / 2f + 0.3f, 0.95f, -0.05f);
        public override Vector2 HitSize => new Vector2(Width * 100f + 4f, Height * 100f + 6f);
        public override Vector3 HitOffset => new Vector3(0f, Height / 2f, -Depth / 2f - 0.04f);

        protected override void BuildBody()
        {
            var t = transform;
            // Walls of horizontal planks with gaps, dark inside showing through, and corner posts
            MeshUtil.Part(PrimitiveType.Cube, t, new Vector3(0f, Height / 2f, 0f), Vector3.zero, new Vector3(Width - 0.03f, Height - 0.02f, Depth - 0.03f), Inside, "Inside");
            float plank = (Height - PlankGap * (Planks - 1)) / Planks;
            for (int i = 0; i < Planks; i++)
            {
                float y = plank / 2f + i * (plank + PlankGap);
                foreach (float z in new[] { -Depth / 2f, Depth / 2f })
                    MeshUtil.Part(PrimitiveType.Cube, t, new Vector3(0f, y, z), Vector3.zero, new Vector3(Width, plank, 0.018f), Wood, "Plank");
                foreach (float x in new[] { -Width / 2f, Width / 2f })
                    MeshUtil.Part(PrimitiveType.Cube, t, new Vector3(x, y, 0f), Vector3.zero, new Vector3(0.018f, plank, Depth), Wood, "Plank");
            }
            foreach (float x in new[] { -Width / 2f, Width / 2f })
                foreach (float z in new[] { -Depth / 2f, Depth / 2f })
                    MeshUtil.Part(PrimitiveType.Cube, t, new Vector3(x, Height / 2f, z), Vector3.zero, new Vector3(0.035f, Height + 0.01f, 0.035f), Post, "Post");

            // "FISH" stenciled across the front
            var stencil = FloatingText.CreateText(t, Loc.Get("BF_CRATE_STENCIL"), Stencil, 1.1f);
            if (stencil != null)
            {
                stencil.fontStyle = TMPro.FontStyles.Bold;
                // Centered on the second plank from the top
                stencil.transform.localPosition = new Vector3(0f, plank / 2f + (Planks - 2) * (plank + PlankGap), -Depth / 2f - 0.012f);
            }

            // The lid: three planks across, sliding back off the top
            _lidClosed = new Vector3(0f, Height + 0.012f, 0f);
            _lid = Pivot("Lid", _lidClosed);
            float lidPlank = (Depth - 2f * 0.012f) / 3f;
            for (int i = 0; i < 3; i++)
                MeshUtil.Part(PrimitiveType.Cube, _lid, new Vector3(0f, 0f, (i - 1) * (lidPlank + 0.012f)), Vector3.zero, new Vector3(Width + 0.02f, 0.02f, lidPlank), Wood, "LidPlank");
            foreach (float x in new[] { -Width * 0.35f, Width * 0.35f })
                MeshUtil.Part(PrimitiveType.Cube, _lid, new Vector3(x, 0.016f, 0f), Vector3.zero, new Vector3(0.04f, 0.014f, Depth), Post, "Batten");
        }

        protected override void ApplyOpen(float open)
        {
            // Slides back, lifting a little, and tips off the back edge
            _lid.localPosition = _lidClosed + new Vector3(0f, 0.03f * Mathf.Sin(open * Mathf.PI), Depth * LidSlide * open);
            _lid.localEulerAngles = new Vector3(LidTip * open, 0f, 0f);
        }

        protected override void SlotPose(int index, int count, float open, out Vector3 position, out Quaternion rotation)
        {
            // Side by side, centered, rising out of the crate as it opens
            position = new Vector3((index - (count - 1) / 2f) * SlotSpacing, ButtY - Sink * (1f - open), 0f);
            rotation = Quaternion.identity;
        }
    }
}
