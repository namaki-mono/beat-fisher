using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// A little cartoon tackle box sitting on the left side of the dock, latch facing the player. It comes in skins
    /// (2.7g) that share one footprint and the lid hinge, so the lid, click area and picker sit the same for all of them.
    /// </summary>
    internal class TackleBoxModel : MonoBehaviour
    {
        public static readonly Vector3 Position = new Vector3(-0.48f, 0.045f, 0.95f);

        // Lid hinge angles: flat on top, or tipped back past vertical
        private const float ClosedAngle = 0f;
        private const float OpenAngle = 105f;
        private const float LidSpeed = 6f;

        // The shared shape: the body, and the lid hinged along its back top edge
        private static readonly Vector3 BodySize = new Vector3(0.34f, 0.14f, 0.2f);
        private static readonly Vector3 Hinge = new Vector3(0f, 0.16f, 0.1f);
        private const float LidZ = -0.1f;
        private static readonly Vector2 LidSize = new Vector2(0.35f, 0.205f);
        private const float FrontZ = -0.103f;

        private static readonly Color Green = new Color(0.25f, 0.6f, 0.45f);
        private static readonly Color Silver = new Color(0.85f, 0.85f, 0.9f);
        private static readonly Color Tray = new Color(0.9f, 0.75f, 0.35f);
        private static readonly Color Red = new Color(0.8f, 0.16f, 0.13f);
        private static readonly Color Chrome = new Color(0.78f, 0.8f, 0.84f);
        private static readonly Color Dark = new Color(0.15f, 0.15f, 0.17f);
        private static readonly Color White = new Color(0.94f, 0.95f, 0.96f);
        private static readonly Color Blue = new Color(0.2f, 0.45f, 0.85f);
        private static readonly Color Yellow = new Color(1f, 0.82f, 0.2f);
        private static readonly Color Orange = new Color(1f, 0.5f, 0.15f);
        private static readonly Color Wood = new Color(0.5f, 0.32f, 0.17f);
        private static readonly Color DarkWood = new Color(0.38f, 0.23f, 0.12f);
        private static readonly Color Gold = new Color(0.95f, 0.75f, 0.25f);

        private Transform _lid;
        private float _angle;
        private float _target;
        private float _wobble;

        /// <param name="skin">A tackle box skin id (Fish/Cosmetic.cs); unknown ids build the Classic box.</param>
        public static TackleBoxModel Create(Transform parent, bool open, string skin)
        {
            var box = new GameObject("TackleBox").transform;
            box.SetParent(parent, false);
            box.localPosition = Position;
            // Front (-Z) faces the player, who stands at the origin
            box.localEulerAngles = new Vector3(0f, Mathf.Atan2(Position.x, Position.z) * Mathf.Rad2Deg, 0f);

            var lid = new GameObject("Lid").transform;
            lid.SetParent(box, false);
            lid.localPosition = Hinge;
            switch (skin)
            {
                case "toolbox": BuildToolbox(box, lid); break;
                case "cooler": BuildCooler(box, lid); break;
                case "lunchbox": BuildLunchbox(box, lid); break;
                case "chest": BuildChest(box, lid); break;
                case "classic": BuildClassic(box, lid); break;
                default:
                    Plugin.Log.Error($"No tackle box model for the skin \"{skin}\".");
                    BuildClassic(box, lid);
                    break;
            }

            var model = box.gameObject.AddComponent<TackleBoxModel>();
            model._lid = lid;
            model._angle = model._target = open ? OpenAngle : ClosedAngle;
            model.ApplyLid();
            return model;
        }

        private static void Body(Transform box, Color color) =>
            MeshUtil.Part(PrimitiveType.Cube, box, new Vector3(0f, BodySize.y / 2f, 0f), Vector3.zero, BodySize, color, "Body");

        private static void Rim(Transform box, Color color) =>
            MeshUtil.Part(PrimitiveType.Cube, box, new Vector3(0f, 0.142f, 0f), Vector3.zero, new Vector3(0.35f, 0.012f, 0.205f), color, "Rim");

        private static void LidPanel(Transform lid, Color color, float thickness = 0.025f) =>
            MeshUtil.Part(PrimitiveType.Cube, lid, new Vector3(0f, thickness / 2f, LidZ), Vector3.zero,
                new Vector3(LidSize.x, thickness, LidSize.y), color, "LidPanel");

        /// <summary>A rounded lid: half a flattened cylinder along the hinge (the lower half hides in the box when closed).</summary>
        private static void Dome(Transform lid, Color color, float height, float width = 0.35f, float x = 0f, string name = "Dome") =>
            MeshUtil.Part(PrimitiveType.Cylinder, lid, new Vector3(x, 0.012f, LidZ), new Vector3(0f, 0f, 90f),
                new Vector3(height * 2f, width / 2f, LidSize.y), color, name);

        // The original: green with silver trim, a gold tray peeking out
        private static void BuildClassic(Transform box, Transform lid)
        {
            Body(box, Green);
            Rim(box, Silver);
            MeshUtil.Part(PrimitiveType.Cube, box, new Vector3(0f, 0.15f, 0.02f), Vector3.zero, new Vector3(0.3f, 0.02f, 0.14f), Tray, "Tray");
            MeshUtil.Part(PrimitiveType.Cube, box, new Vector3(0f, 0.09f, FrontZ), Vector3.zero, new Vector3(0.06f, 0.03f, 0.01f), Silver, "Latch");
            LidPanel(lid, Green);
            MeshUtil.Part(PrimitiveType.Cube, lid, new Vector3(0f, 0.027f, LidZ), Vector3.zero, new Vector3(0.1f, 0.012f, 0.03f), Silver, "Handle");
        }

        // Red steel with a chrome arch handle and rivets
        private static void BuildToolbox(Transform box, Transform lid)
        {
            Body(box, Red);
            Rim(box, Dark);
            MeshUtil.Part(PrimitiveType.Cube, box, new Vector3(0f, 0.11f, FrontZ), Vector3.zero, new Vector3(0.05f, 0.035f, 0.012f), Chrome, "Latch");
            foreach (float x in new[] { -0.15f, 0.15f })
                foreach (float y in new[] { 0.025f, 0.12f })
                    MeshUtil.Part(PrimitiveType.Sphere, box, new Vector3(x, y, FrontZ + 0.002f), Vector3.zero, Vector3.one * 0.013f, Dark, "Rivet");
            LidPanel(lid, Red);
            foreach (float x in new[] { -0.07f, 0.07f })
                MeshUtil.Part(PrimitiveType.Cylinder, lid, new Vector3(x, 0.04f, LidZ), Vector3.zero, new Vector3(0.012f, 0.015f, 0.012f), Chrome, "HandlePost");
            MeshUtil.Part(PrimitiveType.Cylinder, lid, new Vector3(0f, 0.055f, LidZ), new Vector3(0f, 0f, 90f), new Vector3(0.014f, 0.08f, 0.014f), Chrome, "HandleBar");
        }

        // A white cooler with a chunky blue lid and grips
        private static void BuildCooler(Transform box, Transform lid)
        {
            Body(box, White);
            Rim(box, Blue);
            foreach (float x in new[] { -0.18f, 0.18f })
                MeshUtil.Part(PrimitiveType.Cube, box, new Vector3(x, 0.1f, 0f), Vector3.zero, new Vector3(0.03f, 0.035f, 0.1f), Blue, "Grip");
            MeshUtil.Part(PrimitiveType.Cube, box, new Vector3(0f, 0.125f, FrontZ), Vector3.zero, new Vector3(0.07f, 0.03f, 0.012f), Blue, "Latch");
            MeshUtil.Part(PrimitiveType.Cube, lid, new Vector3(0f, 0.022f, LidZ), Vector3.zero, new Vector3(0.36f, 0.044f, 0.21f), Blue, "LidPanel");
            MeshUtil.Part(PrimitiveType.Cube, lid, new Vector3(0f, 0.046f, LidZ), Vector3.zero, new Vector3(0.3f, 0.008f, 0.15f), White, "LidTop");
        }

        // A bright yellow lunchbox with a domed lid, a clasp and a fish sticker
        private static void BuildLunchbox(Transform box, Transform lid)
        {
            Body(box, Yellow);
            Rim(box, Silver);
            MeshUtil.Part(PrimitiveType.Cube, box, new Vector3(0f, 0.115f, FrontZ), Vector3.zero, new Vector3(0.04f, 0.045f, 0.012f), Silver, "Clasp");
            MeshUtil.Part(PrimitiveType.Sphere, box, new Vector3(0.09f, 0.06f, FrontZ + 0.002f), Vector3.zero, new Vector3(0.07f, 0.035f, 0.005f), Orange, "StickerFish");
            MeshUtil.Part(PrimitiveType.Cube, box, new Vector3(0.045f, 0.06f, FrontZ + 0.002f), new Vector3(0f, 0f, 45f), new Vector3(0.025f, 0.025f, 0.004f), Orange, "StickerTail");
            MeshUtil.Part(PrimitiveType.Sphere, box, new Vector3(0.11f, 0.065f, FrontZ - 0.002f), Vector3.zero, Vector3.one * 0.008f, Color.black, "StickerEye");
            LidPanel(lid, Yellow, 0.012f);
            Dome(lid, Yellow, 0.035f);
        }

        // A wooden chest with gold bands, a gold lock plate and a curved lid
        private static void BuildChest(Transform box, Transform lid)
        {
            Body(box, Wood);
            Rim(box, DarkWood);
            foreach (float x in new[] { -0.13f, 0.13f })
                MeshUtil.Part(PrimitiveType.Cube, box, new Vector3(x, 0.07f, 0f), Vector3.zero, new Vector3(0.025f, 0.142f, 0.206f), Gold, "Band");
            MeshUtil.Part(PrimitiveType.Cube, box, new Vector3(0f, 0.11f, FrontZ), Vector3.zero, new Vector3(0.05f, 0.055f, 0.012f), Gold, "Lock");
            MeshUtil.Part(PrimitiveType.Sphere, box, new Vector3(0f, 0.1f, FrontZ - 0.006f), Vector3.zero, Vector3.one * 0.012f, Dark, "Keyhole");
            LidPanel(lid, Wood, 0.012f);
            Dome(lid, Wood, 0.05f);
            foreach (float x in new[] { -0.13f, 0.13f })
                Dome(lid, Gold, 0.053f, 0.025f, x, "LidBand");
        }

        public void SetOpen(bool open)
        {
            _target = open ? OpenAngle : ClosedAngle;
            _wobble = 1f;
        }

        private void Update()
        {
            if (Mathf.Approximately(_angle, _target) && _wobble <= 0f) return;
            _angle = Mathf.Lerp(_angle, _target, 1f - Mathf.Exp(-LidSpeed * Time.deltaTime * 2f));
            if (Mathf.Abs(_angle - _target) < 0.1f) _angle = _target;
            _wobble = Mathf.Max(0f, _wobble - Time.deltaTime * 2.5f);
            ApplyLid();
        }

        private void ApplyLid()
        {
            // A little cartoon bounce of the whole box as the lid moves
            float bounce = Mathf.Sin(_wobble * Mathf.PI * 3f) * _wobble;
            _lid.localEulerAngles = new Vector3(_angle, 0f, 0f);
            transform.localScale = new Vector3(1f + 0.04f * bounce, 1f - 0.05f * bounce, 1f + 0.04f * bounce);
        }
    }
}
