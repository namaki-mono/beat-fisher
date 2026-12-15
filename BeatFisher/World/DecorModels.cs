using BeatFisher.Fish;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>A decoration that shows a catch (the trophy plaque, the aquarium), and can be clicked to open it.</summary>
    internal interface ICatchDisplay
    {
        /// <summary>The catch shown: its cover (null while it loads or without one), song, weight and trait; a null song means no catch yet.</summary>
        void SetCatch(Texture cover, string song, float kg, FishTrait trait);
        /// <summary>Where the click area goes: just in front of the display, its front (-Z) toward the player.</summary>
        Transform HitAnchor { get; }
        /// <summary>The click area's size in the anchor's local meters.</summary>
        Vector2 HitSize { get; }
    }

    /// <summary>
    /// The decoration models (2.7g), procedural like the rest of the dock. Each is built standing at its root's origin,
    /// its front (-Z) toward the player, with a small script for its motion.
    /// </summary>
    internal static class DecorModels
    {
        private static readonly Color Wood = new Color(0.55f, 0.36f, 0.2f);
        private static readonly Color DarkWood = new Color(0.36f, 0.23f, 0.12f);
        private static readonly Color Gold = new Color(0.95f, 0.75f, 0.25f);
        private static readonly Color Metal = new Color(0.2f, 0.2f, 0.22f);
        private static readonly Color Flame = new Color(1f, 0.72f, 0.3f);
        private static readonly Color Orange = new Color(1f, 0.55f, 0.15f);
        private static readonly Color Duck = new Color(1f, 0.85f, 0.15f);
        private static readonly Color Gull = new Color(0.96f, 0.96f, 0.96f);
        private static readonly Color GullWing = new Color(0.62f, 0.66f, 0.7f);
        private static readonly Color Placeholder = new Color(0.75f, 0.78f, 0.82f);

        // Per-item size on top of the spot's own (some read small on the dock)
        private const float SeagullSize = 1.3f;
        private const float DuckSize = 1.4f;
        private const float AquariumSize = 1.25f;

        /// <summary>Builds a decoration under a new child of <paramref name="parent"/> (null for Empty or an unknown id).</summary>
        public static Transform Build(string id, Transform parent)
        {
            if (id == Decoration.EmptyId) return null;
            var root = new GameObject($"Decor_{id}").transform;
            root.SetParent(parent, false);
            switch (id)
            {
                case Decoration.Plaque: BuildPlaque(root); break;
                case Decoration.Aquarium: BuildAquarium(root); break;
                case Decoration.Lantern: BuildLantern(root); break;
                case Decoration.Seagull: BuildSeagull(root); break;
                case Decoration.Duck: BuildDuck(root); break;
                default:
                    Plugin.Log.Error($"No model for the decoration \"{id}\".");
                    Object.Destroy(root.gameObject);
                    return null;
            }
            return root;
        }

        private static Transform Child(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        private static MeshRenderer Transparent(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Color tint, string name)
        {
            var r = MeshUtil.Part(type, parent, position, Vector3.zero, scale, Color.white, name).GetComponent<MeshRenderer>();
            r.sharedMaterial = MaterialFactory.Transparent();
            var block = new MaterialPropertyBlock();
            block.SetColor(MaterialFactory.TransparentTintId, tint);
            r.SetPropertyBlock(block);
            return r;
        }

        private static CoverImage CoverQuad(Transform parent, Vector3 position, float size, float yaw)
        {
            var cover = CoverImage.Create(parent, position, new Vector3(0f, yaw, 0f), size);
            cover.Set(null, Placeholder);
            return cover;
        }

        // A picture frame standing on the dock, leaning back on a leg behind it: the catch's cover under a gold fish
        private static void BuildPlaque(Transform root)
        {
            const float width = 0.34f, height = 0.34f, lean = 15f;
            // Lifted a little so the leaned bottom edge rests on the plank rather than sinking into it
            var frame = Child(root, "Frame", new Vector3(0f, 0.02f, 0f));
            frame.localEulerAngles = new Vector3(lean, 0f, 0f);
            float mid = height / 2f;
            MeshUtil.Part(PrimitiveType.Cube, frame, new Vector3(0f, mid, 0f), Vector3.zero, new Vector3(width, height, 0.025f), Wood, "Panel");
            MeshUtil.Part(PrimitiveType.Cube, frame, new Vector3(0f, mid, 0.003f), Vector3.zero, new Vector3(width + 0.025f, height + 0.025f, 0.02f), Gold, "Border");
            MeshUtil.Part(PrimitiveType.Sphere, frame, new Vector3(0.01f, height + 0.035f, 0f), Vector3.zero, new Vector3(0.11f, 0.06f, 0.025f), Gold, "TrophyFish");
            MeshUtil.Part(PrimitiveType.Cube, frame, new Vector3(-0.055f, height + 0.035f, 0f), new Vector3(0f, 0f, 45f), new Vector3(0.042f, 0.042f, 0.018f), Gold, "TrophyTail");

            // The leg: from high on the frame's back down to the dock behind it
            Vector3 top = frame.localPosition + Quaternion.Euler(lean, 0f, 0f) * new Vector3(0f, height * 0.8f, 0.013f);
            Vector3 foot = new Vector3(0f, 0f, top.z + 0.1f);
            Vector3 along = foot - top;
            MeshUtil.Part(PrimitiveType.Cube, root, (top + foot) / 2f, Quaternion.FromToRotation(Vector3.up, along).eulerAngles,
                new Vector3(0.04f, along.magnitude, 0.012f), DarkWood, "Leg");

            var plaque = root.gameObject.AddComponent<PlaqueDecor>();
            // Just the cover, filling the frame (a gray card until the first catch)
            plaque.Cover = CoverQuad(frame, new Vector3(0f, mid, -0.0135f), 0.28f, 0f);
            plaque.Hit = Child(frame, "HitAnchor", new Vector3(0f, mid, -0.03f));
            plaque.Size = new Vector2(width + 0.03f, height + 0.08f);
            plaque.SetCatch(null, null, 0f, FishTrait.None);
        }

        // A glass tank on a stand: water, sand, weeds, and a fish wearing the catch's cover
        private static void BuildAquarium(Transform root)
        {
            root.localScale = Vector3.one * AquariumSize;
            MeshUtil.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(0.36f, 0.12f, 0.22f), Wood, "Stand");
            MeshUtil.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.125f, 0f), Vector3.zero, new Vector3(0.33f, 0.01f, 0.19f), Metal, "Base");
            MeshUtil.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.3f, 0.02f, 0.16f), new Color(0.92f, 0.82f, 0.55f), "Sand");
            for (int i = 0; i < 3; i++)
                MeshUtil.Part(PrimitiveType.Cylinder, root, new Vector3(0.1f + i * 0.015f, 0.2f, 0.04f - i * 0.02f), new Vector3(0f, 0f, -12f + i * 12f),
                    new Vector3(0.012f, 0.055f + 0.01f * i, 0.012f), new Color(0.3f, 0.75f, 0.35f), "Weed");
            MeshUtil.Part(PrimitiveType.Sphere, root, new Vector3(-0.1f, 0.155f, 0.03f), Vector3.zero, new Vector3(0.05f, 0.03f, 0.04f), new Color(0.55f, 0.55f, 0.6f), "Pebble");

            var fish = Child(root, "Fish", new Vector3(0f, 0.22f, 0f));
            var body = MeshUtil.Part(PrimitiveType.Sphere, fish, Vector3.zero, Vector3.zero, new Vector3(0.12f, 0.075f, 0.036f), Orange, "Body");
            var tail = MeshUtil.Part(PrimitiveType.Cube, fish, new Vector3(-0.075f, 0f, 0f), new Vector3(0f, 0f, 45f), new Vector3(0.045f, 0.045f, 0.011f), Orange, "Tail");
            MeshUtil.Part(PrimitiveType.Sphere, fish, new Vector3(0.042f, 0.015f, 0f), Vector3.zero, new Vector3(0.012f, 0.012f, 0.04f), Color.black, "Eyes");
            var aquarium = root.gameObject.AddComponent<AquariumDecor>();
            aquarium.Fish = fish;
            aquarium.Tinted = new[] { body.GetComponent<MeshRenderer>(), tail.GetComponent<MeshRenderer>() };
            // The cover on both sides, as the fish turns
            aquarium.Covers = new[] { CoverQuad(fish, new Vector3(-0.008f, 0f, -0.0195f), 0.05f, 0f), CoverQuad(fish, new Vector3(-0.008f, 0f, 0.0195f), 0.05f, 180f) };

            // Water and glass last, drawn over what's inside: faint, so the fish and its cover read clearly
            Transparent(root, PrimitiveType.Cube, new Vector3(0f, 0.215f, 0f), new Vector3(0.3f, 0.15f, 0.16f), new Color(0.3f, 0.6f, 0.95f, 0.12f), "Water");
            Transparent(root, PrimitiveType.Cube, new Vector3(0f, 0.23f, 0f), new Vector3(0.32f, 0.2f, 0.18f), new Color(0.85f, 0.95f, 1f, 0.06f), "Glass");
            MeshUtil.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.332f, 0f), Vector3.zero, new Vector3(0.33f, 0.01f, 0.19f), Metal, "Rim");
            aquarium.Hit = Child(root, "HitAnchor", new Vector3(0f, 0.17f, -0.13f));
            aquarium.Size = new Vector2(0.38f, 0.36f);
            aquarium.SetCatch(null, null, 0f, FishTrait.None);
        }

        // A standing lantern: base, corner bars, faint glass, cap and carrying ring around a warm flickering core
        private static void BuildLantern(Transform root)
        {
            MeshUtil.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.01f, 0f), Vector3.zero, new Vector3(0.13f, 0.02f, 0.13f), Metal, "Base");
            foreach (var corner in new[] { new Vector2(1f, 1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) })
                MeshUtil.Part(PrimitiveType.Cube, root, new Vector3(corner.x * 0.056f, 0.105f, corner.y * 0.056f), Vector3.zero, new Vector3(0.012f, 0.17f, 0.012f), Metal, "Bar");
            MeshUtil.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.03f, 0.02f, 0.03f), new Color(0.95f, 0.93f, 0.85f), "Candle");
            var core = MeshUtil.Part(PrimitiveType.Sphere, root, new Vector3(0f, 0.1f, 0f), Vector3.zero, new Vector3(0.06f, 0.09f, 0.06f), Flame, "Flame")
                .GetComponent<MeshRenderer>();
            core.sharedMaterial = MaterialFactory.Glowing(Flame, 0.6f);
            Transparent(root, PrimitiveType.Cube, new Vector3(0f, 0.105f, 0f), new Vector3(0.105f, 0.17f, 0.105f), new Color(1f, 0.92f, 0.75f, 0.12f), "Glass");
            MeshUtil.Part(PrimitiveType.Cube, root, new Vector3(0f, 0.198f, 0f), Vector3.zero, new Vector3(0.14f, 0.02f, 0.14f), Metal, "Cap");
            MeshUtil.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.218f, 0f), Vector3.zero, new Vector3(0.09f, 0.012f, 0.09f), Metal, "Roof");
            MeshUtil.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.234f, 0f), Vector3.zero, new Vector3(0.05f, 0.008f, 0.05f), Metal, "Top");
            // The carrying ring: a half circle of short wire segments
            const int segments = 7;
            const float ring = 0.04f;
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * i / segments, a1 = Mathf.PI * (i + 1) / segments;
                var p0 = new Vector3(Mathf.Cos(a0) * ring, 0.24f + Mathf.Sin(a0) * ring, 0f);
                var p1 = new Vector3(Mathf.Cos(a1) * ring, 0.24f + Mathf.Sin(a1) * ring, 0f);
                var along = p1 - p0;
                MeshUtil.Part(PrimitiveType.Cylinder, root, (p0 + p1) / 2f, Quaternion.FromToRotation(Vector3.up, along).eulerAngles,
                    new Vector3(0.006f, along.magnitude / 2f + 0.002f, 0.006f), Metal, "Ring");
            }
            var flicker = root.gameObject.AddComponent<LanternDecor>();
            flicker.Core = core;
        }

        // A cartoon gull on a stump, turning its head now and then with a little hop
        private static void BuildSeagull(Transform root)
        {
            root.localScale = Vector3.one * SeagullSize;
            MeshUtil.Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.1f, 0.04f, 0.1f), DarkWood, "Stump");
            var bird = Child(root, "Bird", new Vector3(0f, 0.08f, 0f));
            foreach (float x in new[] { -0.02f, 0.02f })
                MeshUtil.Part(PrimitiveType.Cylinder, bird, new Vector3(x, 0.025f, 0f), Vector3.zero, new Vector3(0.006f, 0.025f, 0.006f), Orange, "Leg");
            MeshUtil.Part(PrimitiveType.Sphere, bird, new Vector3(0f, 0.09f, 0.01f), Vector3.zero, new Vector3(0.09f, 0.08f, 0.15f), Gull, "Body");
            foreach (float x in new[] { -1f, 1f })
                MeshUtil.Part(PrimitiveType.Sphere, bird, new Vector3(x * 0.042f, 0.1f, 0.025f), new Vector3(-8f, 0f, 0f), new Vector3(0.025f, 0.05f, 0.13f), GullWing, "Wing");
            MeshUtil.Part(PrimitiveType.Cube, bird, new Vector3(0f, 0.1f, 0.09f), new Vector3(-20f, 0f, 0f), new Vector3(0.05f, 0.012f, 0.05f), GullWing, "Tail");
            var head = Child(bird, "Head", new Vector3(0f, 0.15f, -0.045f));
            MeshUtil.Part(PrimitiveType.Sphere, head, Vector3.zero, Vector3.zero, Vector3.one * 0.06f, Gull, "Skull");
            MeshUtil.Part(PrimitiveType.Cube, head, new Vector3(0f, -0.005f, -0.04f), Vector3.zero, new Vector3(0.012f, 0.012f, 0.035f), Orange, "Beak");
            foreach (float x in new[] { -1f, 1f })
                MeshUtil.Part(PrimitiveType.Sphere, head, new Vector3(x * 0.024f, 0.01f, -0.012f), Vector3.zero, Vector3.one * 0.01f, Color.black, "Eye");
            var gull = root.gameObject.AddComponent<SeagullDecor>();
            gull.Bird = bird;
            gull.Head = head;
        }

        // A yellow rubber duck bobbing and slowly circling on the water
        private static void BuildDuck(Transform root)
        {
            root.localScale = Vector3.one * DuckSize;
            var duck = Child(root, "Duck", Vector3.zero);
            MeshUtil.Part(PrimitiveType.Sphere, duck, new Vector3(0f, 0.025f, 0f), Vector3.zero, new Vector3(0.12f, 0.08f, 0.15f), Duck, "Body");
            MeshUtil.Part(PrimitiveType.Sphere, duck, new Vector3(0f, 0.05f, 0.065f), new Vector3(-30f, 0f, 0f), new Vector3(0.05f, 0.04f, 0.04f), Duck, "Tail");
            MeshUtil.Part(PrimitiveType.Sphere, duck, new Vector3(0f, 0.09f, -0.04f), Vector3.zero, Vector3.one * 0.075f, Duck, "Head");
            MeshUtil.Part(PrimitiveType.Sphere, duck, new Vector3(0f, 0.083f, -0.083f), Vector3.zero, new Vector3(0.04f, 0.015f, 0.035f), Orange, "Beak");
            foreach (float x in new[] { -1f, 1f })
                MeshUtil.Part(PrimitiveType.Sphere, duck, new Vector3(x * 0.022f, 0.1f, -0.07f), Vector3.zero, Vector3.one * 0.011f, Color.black, "Eye");
            root.gameObject.AddComponent<DuckDecor>().Duck = duck;
        }
    }

    /// <summary>The trophy plaque: the catch's cover filling the frame, or a plain gray card before the first catch.</summary>
    internal class PlaqueDecor : MonoBehaviour, ICatchDisplay
    {
        public CoverImage Cover;
        public Transform Hit;
        public Vector2 Size;

        public Transform HitAnchor => Hit;
        public Vector2 HitSize => Size;

        public void SetCatch(Texture cover, string song, float kg, FishTrait trait) =>
            Cover.Set(cover, new Color(0.75f, 0.78f, 0.82f));
    }

    /// <summary>
    /// The aquarium's fish: swims slowly back and forth, turning at the ends, wearing the catch's cover and colored like
    /// the caught fish (the cover's color, gold for a Golden fish).
    /// </summary>
    internal class AquariumDecor : MonoBehaviour, ICatchDisplay
    {
        private const float Reach = 0.07f;
        private const float Speed = 0.6f;
        private static readonly Color Plain = new Color(1f, 0.55f, 0.15f);
        public Transform Fish;
        public CoverImage[] Covers;
        public MeshRenderer[] Tinted;
        public Transform Hit;
        public Vector2 Size;
        private float _time;
        private float _yaw;

        public Transform HitAnchor => Hit;
        public Vector2 HitSize => Size;

        public void SetCatch(Texture cover, string song, float kg, FishTrait trait)
        {
            foreach (var c in Covers)
            {
                c.gameObject.SetActive(cover != null);
                if (cover != null) c.Set(cover, Color.white);
            }
            // The caught fish's look: gold for a Golden fish, else the cover's color (plain orange until there's one)
            var tint = trait == FishTrait.Golden ? MaterialFactory.Glowing(FishTraits.Color(FishTrait.Golden), 0.3f)
                : MaterialFactory.Opaque(cover is Texture2D texture ? BeatSaver.PondFish.AverageColor(texture) : Plain);
            foreach (var r in Tinted) r.sharedMaterial = tint;
        }

        private void Update()
        {
            _time += Time.deltaTime;
            float x = Mathf.Sin(_time * Speed) * Reach;
            float heading = Mathf.Cos(_time * Speed);
            // Faces where it's going: +X one way, turned round the other
            _yaw = Mathf.MoveTowardsAngle(_yaw, heading >= 0f ? 0f : 180f, 240f * Time.deltaTime);
            Fish.localPosition = new Vector3(x, 0.22f + Mathf.Sin(_time * 1.7f) * 0.01f, Mathf.Sin(_time * 0.4f) * 0.015f);
            Fish.localEulerAngles = new Vector3(0f, _yaw, Mathf.Sin(_time * 6f) * 6f);
        }
    }

    /// <summary>The lantern's flicker: its glow and a faint wobble of the flame.</summary>
    internal class LanternDecor : MonoBehaviour
    {
        public MeshRenderer Core;
        private MaterialPropertyBlock _block;
        private Vector3 _coreScale;
        private float _seed;

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            _coreScale = Core.transform.localScale;
            _seed = Random.value * 10f;
        }

        private void Update()
        {
            float t = Time.time + _seed;
            float noise = Mathf.PerlinNoise(t * 3f, 0.3f);
            _block.SetColor(MaterialFactory.OpaqueColorId, new Color(1f, 0.72f, 0.3f, 0.5f + 0.15f * noise));
            Core.SetPropertyBlock(_block);
            Core.transform.localScale = Vector3.Scale(_coreScale, new Vector3(1f, 0.92f + 0.12f * noise, 1f));
        }
    }

    /// <summary>The seagull: every few seconds it turns its head somewhere new, sometimes with a little hop.</summary>
    internal class SeagullDecor : MonoBehaviour
    {
        public Transform Bird;
        public Transform Head;
        private float _next;
        private float _targetYaw;
        private float _yaw;
        private float _hop = 1f;

        private void Update()
        {
            if (Time.time >= _next)
            {
                _next = Time.time + Random.Range(1.5f, 4.5f);
                _targetYaw = Random.Range(-70f, 70f);
                if (Random.value < 0.35f) _hop = 0f;
            }
            _yaw = Mathf.MoveTowardsAngle(_yaw, _targetYaw, 300f * Time.deltaTime);
            Head.localEulerAngles = new Vector3(0f, _yaw, 0f);
            _hop = Mathf.Min(1f, _hop + Time.deltaTime * 3f);
            Bird.localPosition = new Vector3(0f, 0.08f + Mathf.Sin(_hop * Mathf.PI) * 0.03f, 0f);
        }
    }

    /// <summary>The rubber duck: bobs on the water and drifts round a small circle, turning as it goes.</summary>
    internal class DuckDecor : MonoBehaviour
    {
        private const float Circle = 0.12f;
        public Transform Duck;
        private float _time;

        private void Update()
        {
            _time += Time.deltaTime;
            float a = _time * 0.25f;
            Duck.localPosition = new Vector3(Mathf.Cos(a) * Circle, Mathf.Sin(_time * 1.8f) * 0.008f, Mathf.Sin(a) * Circle);
            // Heading along the circle, with a gentle rock
            Duck.localEulerAngles = new Vector3(Mathf.Sin(_time * 1.8f) * 4f, -a * Mathf.Rad2Deg + 180f, Mathf.Sin(_time * 1.3f) * 3f);
        }
    }
}
