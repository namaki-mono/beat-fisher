using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>Cartoon splash: expanding ripple rings plus a few droplets. Destroys itself when finished.</summary>
    internal class SplashFx : MonoBehaviour
    {
        private static int TintId => MaterialFactory.TransparentTintId;
        private static Mesh _ringMesh;

        private MeshRenderer[] _rings;
        private float[] _ringDelays;
        private Transform[] _drops;
        private Vector3[] _dropVelocities;
        private MaterialPropertyBlock _block;
        private float _time;
        private float _scale;

        private const float RingDuration = 1.1f;

        /// <summary>Spawns a splash. Size 1 is a cast landing; small values make gentle nibble ripples.</summary>
        public static void Spawn(Transform parent, Vector3 position, float size, int ringCount = 3, int dropCount = 6)
        {
            if (_ringMesh == null)
                _ringMesh = MeshUtil.Ring(0.85f, 0.85f, 1f, 1f, 40, Color.white, Color.white);

            var go = new GameObject("Splash");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(position.x, Lake.SurfaceY + 0.003f, position.z);
            var fx = go.AddComponent<SplashFx>();
            fx._scale = size;
            fx._block = new MaterialPropertyBlock();

            fx._rings = new MeshRenderer[ringCount];
            fx._ringDelays = new float[ringCount];
            for (int i = 0; i < ringCount; i++)
            {
                fx._rings[i] = MeshUtil.MeshObject("Ripple", go.transform, _ringMesh, MaterialFactory.Transparent()).GetComponent<MeshRenderer>();
                fx._rings[i].transform.localScale = Vector3.zero;
                fx._ringDelays[i] = i * 0.18f;
            }

            fx._drops = new Transform[dropCount];
            fx._dropVelocities = new Vector3[dropCount];
            for (int i = 0; i < dropCount; i++)
            {
                fx._drops[i] = MeshUtil.Part(PrimitiveType.Sphere, go.transform, Vector3.zero, Vector3.zero, Vector3.one * 0.035f * size, new Color(0.75f, 0.92f, 1f), "Drop").transform;
                float a = i / (float)dropCount * Mathf.PI * 2f + Random.value * 0.5f;
                fx._dropVelocities[i] = new Vector3(Mathf.Cos(a) * 0.8f, 2.2f + Random.value * 0.8f, Mathf.Sin(a) * 0.8f) * size;
            }
        }

        public static void ClearCache()
        {
            if (_ringMesh != null) Destroy(_ringMesh);
            _ringMesh = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;

            bool anyAlive = false;
            for (int i = 0; i < _rings.Length; i++)
            {
                float t = (_time - _ringDelays[i]) / RingDuration;
                if (t < 0f) { anyAlive = true; continue; }
                if (t > 1f) { _rings[i].enabled = false; continue; }
                anyAlive = true;

                float radius = Mathf.Lerp(0.05f, 0.6f, 1f - (1f - t) * (1f - t)) * _scale;
                _rings[i].transform.localScale = new Vector3(radius, 1f, radius);
                _block.SetColor(TintId, new Color(1f, 1f, 1f, (1f - t) * 0.8f));
                _rings[i].SetPropertyBlock(_block);
            }

            for (int i = 0; i < _drops.Length; i++)
            {
                if (_drops[i] == null) continue;
                _dropVelocities[i] += Vector3.down * 9.8f * dt;
                _drops[i].localPosition += _dropVelocities[i] * dt;
                if (_drops[i].localPosition.y < 0f)
                {
                    Destroy(_drops[i].gameObject);
                    _drops[i] = null;
                    continue;
                }
                anyAlive = true;
            }

            if (!anyAlive)
                Destroy(gameObject);
        }
    }
}
