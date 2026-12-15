using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// Ambient life on the lake: sparkling glints, the odd lazy ripple, and dark fish shadows drifting under the
    /// surface. Purely cosmetic, and kept away from the shallows in front of the dock.
    /// </summary>
    internal class LakeLife : MonoBehaviour
    {
        private int _glintCount = 14;
        private const float GlintLife = 0.9f;
        private int _shadowCount = 5;
        private float _shadowSpeed = 0.45f;
        private float _shadowScale = 1f;

        // Solid deep blue rather than a see-through tint: the transparent shader may blend additively
        private static readonly Color ShadowColor = new Color(0.03f, 0.1f, 0.2f);

        private Transform _worldRoot;
        private MaterialPropertyBlock _block;
        private Mesh _glintMesh;
        private Mesh _shadowMesh;
        private MeshRenderer[] _glints;
        private float[] _glintAge;
        private float[] _glintSize;
        private Transform[] _shadows;
        private Vector3[] _shadowTargets;
        private float[] _shadowPhase;
        private float _nextRipple;

        private static int TintId => MaterialFactory.TransparentTintId;

        public static LakeLife Create(Transform worldRoot)
        {
            var go = new GameObject("LakeLife");
            go.transform.SetParent(worldRoot, false);
            var life = go.AddComponent<LakeLife>();
            life._worldRoot = worldRoot;
            life.Build();
            return life;
        }

        private void Build()
        {
            // Fewer, and in Mini smaller and slower, on smaller ponds
            if (Lake.Shape.IsMini) { _glintCount = 4; _shadowCount = 2; _shadowSpeed = 0.2f; _shadowScale = 0.5f; }
            else if (Lake.Shape.Size == PondSize.Standard) { _glintCount = 8; _shadowCount = 3; }

            _block = new MaterialPropertyBlock();
            var transparent = MaterialFactory.Transparent();

            // Glints: tiny flat four-point stars that flash and fade
            _glintMesh = MeshUtil.Star();
            _glints = new MeshRenderer[_glintCount];
            _glintAge = new float[_glintCount];
            _glintSize = new float[_glintCount];
            for (int i = 0; i < _glintCount; i++)
            {
                _glints[i] = MeshUtil.MeshObject("Glint", transform, _glintMesh, transparent).GetComponent<MeshRenderer>();
                _glintAge[i] = Random.value * GlintLife * 3f;   // staggered start
                Respawn(i);
            }

            // Fish shadows: soft dark ovals with a little tail, wandering below the surface
            _shadowMesh = MeshUtil.Ellipse(0.32f, 0.11f, 20, Color.white, Color.white);
            var shadowMaterial = MaterialFactory.Opaque(ShadowColor);
            _shadows = new Transform[_shadowCount];
            _shadowTargets = new Vector3[_shadowCount];
            _shadowPhase = new float[_shadowCount];
            for (int i = 0; i < _shadowCount; i++)
            {
                var shadow = new GameObject("FishShadow").transform;
                shadow.SetParent(transform, false);
                MeshUtil.MeshObject("Body", shadow, _shadowMesh, shadowMaterial);
                var tail = MeshUtil.MeshObject("Tail", shadow, _shadowMesh, shadowMaterial);
                tail.transform.localPosition = new Vector3(-0.34f, 0f, 0f);
                tail.transform.localScale = new Vector3(0.35f, 1f, 0.9f);
                shadow.position = RandomSpot(0.75f);
                shadow.localScale = Vector3.one * ((0.8f + Random.value * 0.7f) * _shadowScale);
                _shadows[i] = shadow;
                _shadowTargets[i] = RandomSpot(0.75f);
                _shadowPhase[i] = Random.value * 10f;
            }

            _nextRipple = Time.time + 2f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            for (int i = 0; i < _glintCount; i++)
            {
                _glintAge[i] += dt;
                float t = _glintAge[i] / GlintLife;
                if (t >= 1f)
                {
                    // Rest a moment before flashing somewhere else
                    if (_glintAge[i] > GlintLife + 0.4f) { _glintAge[i] = 0f; Respawn(i); }
                    _glints[i].enabled = false;
                    continue;
                }
                _glints[i].enabled = true;
                float flash = Mathf.Sin(t * Mathf.PI);
                _glints[i].transform.localScale = Vector3.one * (_glintSize[i] * (0.4f + 0.6f * flash));
                _block.SetColor(TintId, new Color(1f, 1f, 1f, flash * 0.85f));
                _glints[i].SetPropertyBlock(_block);
            }

            for (int i = 0; i < _shadowCount; i++)
            {
                var shadow = _shadows[i];
                Vector3 to = _shadowTargets[i] - shadow.position;
                to.y = 0f;
                if (to.magnitude < 0.3f)
                {
                    _shadowTargets[i] = RandomSpot(0.75f);
                    continue;
                }
                // Meander: wobble the heading a little, ease the turn
                float wobble = Mathf.Sin(Time.time * 1.7f + _shadowPhase[i]) * 18f;
                var heading = Quaternion.LookRotation(to.normalized) * Quaternion.Euler(0f, wobble, 0f);
                var facing = heading * Quaternion.Euler(0f, -90f, 0f);   // the oval's long axis is X
                shadow.rotation = Quaternion.Slerp(shadow.rotation, facing, dt * 1.5f);
                shadow.position += (shadow.rotation * Vector3.right) * (_shadowSpeed * dt);
            }

            if (Time.time >= _nextRipple)
            {
                _nextRipple = Time.time + 2.5f + Random.value * 3.5f;
                SplashFx.Spawn(_worldRoot, RandomSpot(0.85f), (0.5f + Random.value * 0.4f) * _shadowScale, ringCount: 1, dropCount: 0);
            }
        }

        private void Respawn(int i)
        {
            var spot = RandomSpot(0.9f);
            spot.y = Lake.SurfaceY + 0.006f;
            _glints[i].transform.position = spot;
            _glints[i].transform.rotation = Quaternion.Euler(0f, Random.value * 90f, 0f);
            _glintSize[i] = 0.08f + Random.value * 0.1f;
        }

        /// <summary>A random point on the water, kept clear of the shallows right in front of the dock (when there is one).</summary>
        private static Vector3 RandomSpot(float maxFactor)
        {
            // The first 2.5 m past the near shore (z = 4 on Full and Standard)
            float clearZ = Lake.Shape.HasDock ? Lake.Center.z - Lake.RadiusZ + 2.5f : float.MinValue;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                var p = LakeDecor.LakePoint(Random.value * 360f, Mathf.Sqrt(Random.value) * maxFactor, Lake.SurfaceY + 0.003f);
                if (p.z > clearZ) return p;
            }
            return new Vector3(Lake.Center.x, Lake.SurfaceY + 0.003f, Lake.Center.z);
        }

        private void OnDestroy()
        {
            if (_glintMesh != null) Destroy(_glintMesh);
            if (_shadowMesh != null) Destroy(_shadowMesh);
        }
    }
}
