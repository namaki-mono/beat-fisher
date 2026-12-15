using BeatFisher.Fish;
using BeatFisher.Minigame.Traits.Views;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// A hint in the water that the fish circling the bobber has a trait. Each trait's view draws its own hint from what's here
    /// (the glints, their ages and offsets, the bobber). Starts a moment into the wait, as if the fish just swam up.
    /// </summary>
    internal class TraitTell : MonoBehaviour
    {
        public const int GlintCount = 6;
        public const float StartDelay = 1.5f;
        public const float PopLife = 0.5f;

        private Mesh _mesh;
        private MeshRenderer[] _glints;
        private MaterialPropertyBlock _block;
        private FishTrait _trait;
        private TraitView _view;

        // What a trait's hint can reach
        public Transform WorldRoot { get; private set; }
        public Bobber Bobber { get; private set; }
        /// <summary>Seconds since the hint began, including <see cref="StartDelay"/>.</summary>
        public float Time { get; private set; }
        /// <summary>When the hint's next event is due, in <see cref="Time"/>.</summary>
        public float Next { get; set; }
        /// <summary>A counter for hints that alternate.</summary>
        public int Step { get; set; }
        /// <summary>The water's surface at the bobber.</summary>
        public Vector3 Center { get; private set; }
        /// <summary>The trait's color.</summary>
        public Color Color { get; private set; }
        /// <summary>Each glint's age, for hints that pop them in and out.</summary>
        public float[] Age { get; private set; }
        /// <summary>Each glint's offset from the bobber, for hints that place them once.</summary>
        public Vector3[] Offset { get; private set; }

        public static TraitTell Create(Transform worldRoot, Bobber bobber)
        {
            var go = new GameObject("TraitTell");
            go.transform.SetParent(worldRoot, false);
            var tell = go.AddComponent<TraitTell>();
            tell.WorldRoot = worldRoot;
            tell.Bobber = bobber;
            tell.Build();
            go.SetActive(false);
            return tell;
        }

        private void Build()
        {
            _block = new MaterialPropertyBlock();
            _mesh = MeshUtil.Star();
            var transparent = MaterialFactory.Transparent();
            _glints = new MeshRenderer[GlintCount];
            Age = new float[GlintCount];
            Offset = new Vector3[GlintCount];
            for (int i = 0; i < GlintCount; i++)
                _glints[i] = MeshUtil.MeshObject("TellGlint", transform, _mesh, transparent).GetComponent<MeshRenderer>();
        }

        /// <summary>Starts the tell for a circling fish (no-op for a fish without a trait).</summary>
        public void Begin(FishTrait trait)
        {
            _trait = trait;
            if (trait == FishTrait.None)
            {
                Stop();
                return;
            }
            _view = TraitViews.Create(trait);
            Time = 0f;
            Next = StartDelay;
            Step = 0;
            for (int i = 0; i < GlintCount; i++)
            {
                Age[i] = PopLife;
                _glints[i].enabled = false;
            }
            gameObject.SetActive(true);
        }

        public void Stop()
        {
            _trait = FishTrait.None;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (Bobber == null || Bobber.State != Bobber.Mode.Floating) return;
            Time += UnityEngine.Time.deltaTime;
            if (Time < StartDelay) return;

            Vector3 center = Bobber.transform.position;
            center.y = Lake.SurfaceY + 0.008f;
            Center = center;
            Color = FishTraits.Color(_trait);
            _view.Tell(this);
        }

        public void Glint(int i, Vector3 position, float size, float alpha, Color color)
        {
            var glint = _glints[i];
            glint.enabled = alpha > 0.01f;
            if (!glint.enabled) return;
            glint.transform.position = position;
            glint.transform.localScale = Vector3.one * size;
            color.a = Mathf.Clamp01(alpha);
            _block.SetColor(MaterialFactory.TransparentTintId, color);
            glint.SetPropertyBlock(_block);
        }

        public void HideGlint(int i) => _glints[i].enabled = false;

        public int Oldest()
        {
            int oldest = 0;
            for (int i = 1; i < GlintCount; i++)
                if (Age[i] > Age[oldest]) oldest = i;
            return oldest;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
