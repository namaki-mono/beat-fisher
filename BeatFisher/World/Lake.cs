using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// The lake: an elliptical pond in front of the player that the menu panels float over.
    /// Drawn just above the menu floor (y = 0) so no floor geometry has to be cut away.
    /// </summary>
    internal class Lake : MonoBehaviour
    {
        // Player stands at the origin facing +Z; the panels sit at z ≈ 4.35, spanning x ≈ ±6.
        /// <summary>The lake's current ellipse (the Pond Size setting: Core/PondLayout swaps it).</summary>
        public static PondShape Shape { get; set; } = PondShape.Full;
        public static Vector3 Center => Shape.Center;
        public static float RadiusX => Shape.RadiusX;
        public static float RadiusZ => Shape.RadiusZ;
        public const float SurfaceY = 0.015f;

        private static readonly Color DeepWater = new Color(0.06f, 0.2f, 0.38f, 1f);
        // Kept fairly dark so the game's white menu text stays readable over the water
        private static readonly Color ShallowWater = new Color(0.16f, 0.44f, 0.58f, 1f);
        private static readonly Color Sand = new Color(0.93f, 0.84f, 0.6f, 1f);

        public static Lake Create(Transform parent)
        {
            var go = new GameObject("Lake");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(Center.x, SurfaceY, Center.z);
            var lake = go.AddComponent<Lake>();
            lake.Build();
            return lake;
        }

        /// <summary>How far out from the lake's center a world position (XZ) is: 0 at the center, 1 at the shore (and beyond).</summary>
        public static float ShoreDistance01(Vector3 worldPos)
        {
            float dx = (worldPos.x - Center.x) / RadiusX;
            float dz = (worldPos.z - Center.z) / RadiusZ;
            return Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz));
        }

        /// <summary>True if a world position (XZ) lies on the water.</summary>
        public static bool Contains(Vector3 worldPos)
        {
            float dx = (worldPos.x - Center.x) / RadiusX;
            float dz = (worldPos.z - Center.z) / RadiusZ;
            return dx * dx + dz * dz <= 1f;
        }

        private void Build()
        {
            // Animated water: deep-center / shallow-edge gradient with drifting light bands (vertex colors)
            WaterSurface.Create(transform, RadiusX, RadiusZ, DeepWater, ShallowWater);

            var shore = MeshUtil.MeshObject("Shore", transform,
                MeshUtil.Ring(RadiusX, RadiusZ, RadiusX + Shape.ShoreWidth, RadiusZ + Shape.ShoreWidth, 96, Color.white, Color.white),
                MaterialFactory.Opaque(Sand));
            shore.transform.localPosition = new Vector3(0f, -0.005f, 0f);
        }
    }
}
