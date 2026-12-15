using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// Static scenery around the lake: a little wooden dock under the player (with the rod stand on it),
    /// reeds and cattails along the shore, rocks, and notched lily pads with the odd flower.
    /// </summary>
    internal static class LakeDecor
    {
        private static readonly Color PlankA = new Color(0.62f, 0.42f, 0.24f);
        private static readonly Color PlankB = new Color(0.56f, 0.37f, 0.21f);
        private static readonly Color Post = new Color(0.42f, 0.28f, 0.16f);
        private static readonly Color Reed = new Color(0.36f, 0.6f, 0.28f);
        private static readonly Color Cattail = new Color(0.45f, 0.28f, 0.16f);
        private static readonly Color Rock = new Color(0.55f, 0.56f, 0.6f);
        private static readonly Color RockDark = new Color(0.44f, 0.45f, 0.5f);
        private static readonly Color LilyPad = new Color(0.35f, 0.72f, 0.3f);
        private static readonly Color Petal = new Color(1f, 0.62f, 0.78f);
        private static readonly Color FlowerHeart = new Color(1f, 0.85f, 0.3f);

        // The dock runs from behind the player out over the near shore (z = 1.5)
        private const float DockHalfWidth = 0.75f;
        private const float DockStartZ = -0.7f;
        internal const float DockEndZ = 2.7f;
        private const float DockTop = 0.045f;

        // The Standard pond keeps one reed or rock spot in Every and fewer lily pads
        private const int StandardEvery = 2;
        private const int FullLilyPads = 22;
        private const int StandardLilyPads = 8;

        /// <summary>Builds the scenery for a pond size: Full as it always was, Standard sparser, Mini none (just the water).</summary>
        public static void Build(Transform lakeRoot, Transform worldRoot, PondShape shape)
        {
            if (shape.IsMini) return;
            bool standard = shape.Size == PondSize.Standard;
            int every = standard ? StandardEvery : 1;
            var rng = new System.Random(4242);
            BuildDock(worldRoot);
            BuildReeds(worldRoot, rng, every);
            BuildRocks(worldRoot, rng, every);
            BuildLilyPads(lakeRoot, rng, standard ? StandardLilyPads : FullLilyPads);
        }

        /// <summary>A point on (factor 1) or inside the lake's ellipse, in world space.</summary>
        public static Vector3 LakePoint(float angleDeg, float factor, float y = 0f)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Lake.Center.x + Mathf.Cos(a) * Lake.RadiusX * factor, y, Lake.Center.z + Mathf.Sin(a) * Lake.RadiusZ * factor);
        }

        private static void BuildDock(Transform root)
        {
            var dock = new GameObject("Dock").transform;
            dock.SetParent(root, false);

            const float plankDepth = 0.36f, gap = 0.035f;
            int i = 0;
            for (float z = DockStartZ; z + plankDepth <= DockEndZ + 0.01f; z += plankDepth + gap, i++)
            {
                // Slight random sag/twist per plank keeps it hand-made looking
                float tilt = (i % 3 - 1) * 0.6f;
                MeshUtil.Part(PrimitiveType.Cube, dock, new Vector3(0f, DockTop - 0.02f, z + plankDepth / 2f), new Vector3(0f, tilt, 0f),
                    new Vector3(DockHalfWidth * 2f, 0.04f, plankDepth), i % 2 == 0 ? PlankA : PlankB, "Plank");
            }

            // Side beams and posts dipping into the water at the far end
            MeshUtil.Part(PrimitiveType.Cube, dock, new Vector3(-DockHalfWidth + 0.04f, DockTop - 0.06f, (DockStartZ + DockEndZ) / 2f), Vector3.zero,
                new Vector3(0.08f, 0.06f, DockEndZ - DockStartZ), Post, "BeamL");
            MeshUtil.Part(PrimitiveType.Cube, dock, new Vector3(DockHalfWidth - 0.04f, DockTop - 0.06f, (DockStartZ + DockEndZ) / 2f), Vector3.zero,
                new Vector3(0.08f, 0.06f, DockEndZ - DockStartZ), Post, "BeamR");
            foreach (float x in new[] { -DockHalfWidth + 0.05f, DockHalfWidth - 0.05f })
            {
                foreach (float z in new[] { 1.7f, DockEndZ - 0.05f })
                    MeshUtil.Part(PrimitiveType.Cylinder, dock, new Vector3(x, 0.02f, z), Vector3.zero, new Vector3(0.09f, 0.12f, 0.09f), Post, "Post");
            }
        }

        private static void BuildReeds(Transform root, System.Random rng, int every)
        {
            // Clusters along the near half of the shore, clear of the dock
            float[] angles = { 200f, 212f, 226f, 241f, 255f, 285f, 299f, 314f, 328f, 340f };
            for (int a = 0; a < angles.Length; a += every)
            {
                float angle = angles[a];
                var cluster = new GameObject("Reeds").transform;
                cluster.SetParent(root, false);
                cluster.position = LakePoint(angle + (float)(rng.NextDouble() * 4 - 2), 1.005f);
                int stalks = 4 + rng.Next(4);
                for (int s = 0; s < stalks; s++)
                {
                    var stalk = new GameObject("Stalk").transform;
                    stalk.SetParent(cluster, false);
                    stalk.localPosition = new Vector3((float)(rng.NextDouble() - 0.5) * 0.5f, 0f, (float)(rng.NextDouble() - 0.5) * 0.4f);
                    float height = 0.55f + (float)rng.NextDouble() * 0.6f;
                    MeshUtil.Part(PrimitiveType.Cylinder, stalk, new Vector3(0f, height / 2f, 0f), Vector3.zero, new Vector3(0.018f, height / 2f, 0.018f), Reed, "Stem");
                    if (rng.NextDouble() < 0.55)
                        MeshUtil.Part(PrimitiveType.Capsule, stalk, new Vector3(0f, height - 0.04f, 0f), Vector3.zero, new Vector3(0.045f, 0.075f, 0.045f), Cattail, "Cattail");
                    else
                        MeshUtil.Part(PrimitiveType.Cube, stalk, new Vector3(0.02f, height * 0.75f, 0f), new Vector3(0f, 0f, -25f), new Vector3(0.012f, height * 0.45f, 0.03f), Reed, "Leaf");
                    stalk.gameObject.AddComponent<Sway>().Init((float)rng.NextDouble() * 10f, 2.5f + (float)rng.NextDouble() * 3f);
                }
            }
        }

        private static void BuildRocks(Transform root, System.Random rng, int every)
        {
            // Along the shore, plus a couple beside the dock where it meets the water
            float[] angles = { 205f, 233f, 248f, 262f, 278f, 292f, 307f, 335f };
            for (int a = 0; a < angles.Length; a += every)
                Rocks(root, LakePoint(angles[a], 1.02f), rng, 2 + rng.Next(2));
            Rocks(root, new Vector3(-DockHalfWidth - 0.35f, 0f, 1.4f), rng, 3);
            Rocks(root, new Vector3(DockHalfWidth + 0.3f, 0f, 1.6f), rng, 2);
        }

        private static void Rocks(Transform root, Vector3 at, System.Random rng, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float size = 0.12f + (float)rng.NextDouble() * 0.22f;
                var pos = at + new Vector3((float)(rng.NextDouble() - 0.5) * 0.5f, size * 0.15f, (float)(rng.NextDouble() - 0.5) * 0.4f);
                var euler = new Vector3(0f, (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() - 0.5) * 20f);
                MeshUtil.Part(PrimitiveType.Sphere, root, pos, euler, new Vector3(size * 1.3f, size * 0.6f, size), i % 2 == 0 ? Rock : RockDark, "Rock");
            }
        }

        private static void BuildLilyPads(Transform lakeRoot, System.Random rng, int count)
        {
            var padMesh = MeshUtil.Notched(1f, 24, 50f, Color.white, new Color(0.85f, 0.85f, 0.85f, 1f));
            var padMaterial = MaterialFactory.Opaque(LilyPad);
            for (int i = 0; i < count; i++)
            {
                // Mostly in the shallows away from the dock, a few drifting further out
                float angle = (float)rng.NextDouble() * 360f;
                float factor = 0.45f + (float)rng.NextDouble() * 0.5f;
                var world = LakePoint(angle, factor, Lake.SurfaceY + 0.004f);
                if (world.z < 3.5f && Mathf.Abs(world.x) < 2.5f) continue;

                float size = 0.3f + (float)rng.NextDouble() * 0.35f;
                var pad = MeshUtil.MeshObject("LilyPad", lakeRoot, padMesh, padMaterial);
                pad.transform.position = world;
                pad.transform.localScale = new Vector3(size, 1f, size);
                pad.transform.localEulerAngles = new Vector3(0f, (float)rng.NextDouble() * 360f, 0f);

                if (rng.NextDouble() < 0.3)
                    Flower(lakeRoot, world + new Vector3(0f, 0.01f, 0f), size, rng);
            }
        }

        private static void Flower(Transform parent, Vector3 at, float padSize, System.Random rng)
        {
            var flower = new GameObject("Flower").transform;
            flower.SetParent(parent, false);
            flower.position = at;
            flower.localEulerAngles = new Vector3(0f, (float)rng.NextDouble() * 360f, 0f);
            float s = 0.35f + padSize * 0.4f;
            for (int p = 0; p < 6; p++)
            {
                float a = p * 60f;
                MeshUtil.Part(PrimitiveType.Sphere, flower, Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.04f * s, 0.07f * s),
                    new Vector3(-30f, a, 0f), new Vector3(0.07f, 0.03f, 0.13f) * s, Petal, "Petal");
            }
            MeshUtil.Part(PrimitiveType.Sphere, flower, new Vector3(0f, 0.06f * s, 0f), Vector3.zero, Vector3.one * 0.06f * s, FlowerHeart, "Heart");
        }
    }

    /// <summary>Gentle back-and-forth sway around the object's base (reeds in the breeze).</summary>
    internal class Sway : MonoBehaviour
    {
        private float _phase;
        private float _amplitude;
        private Quaternion _rest;

        public void Init(float phase, float amplitudeDeg)
        {
            _phase = phase;
            _amplitude = amplitudeDeg;
            _rest = transform.localRotation;
        }

        private void Update()
        {
            float t = Time.time * 1.1f + _phase;
            transform.localRotation = _rest * Quaternion.Euler(Mathf.Sin(t) * _amplitude, 0f, Mathf.Sin(t * 0.7f + 1.3f) * _amplitude * 0.6f);
        }
    }
}
