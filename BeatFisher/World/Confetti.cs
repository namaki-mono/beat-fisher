using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>A little burst of tumbling confetti (level ups). Cleans itself up.</summary>
    internal class Confetti : MonoBehaviour
    {
        private const float Lifetime = 2.2f;
        private const float Gravity = 2.5f;
        private const float Drag = 1.6f;

        private static readonly Color[] Colors =
        {
            new Color(1f, 0.82f, 0.4f),
            new Color(1f, 0.45f, 0.55f),
            new Color(0.45f, 0.85f, 1f),
            new Color(0.55f, 0.95f, 0.5f),
            new Color(0.8f, 0.6f, 1f),
        };

        private Transform[] _bits;
        private Vector3[] _velocity;
        private Vector3[] _spin;
        private float _time;

        public static void Burst(Transform parent, Vector3 position, int count = 36, float speed = 1.6f)
        {
            var go = new GameObject("Confetti");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var fx = go.AddComponent<Confetti>();
            fx._bits = new Transform[count];
            fx._velocity = new Vector3[count];
            fx._spin = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                var color = Colors[i % Colors.Length];
                fx._bits[i] = MeshUtil.Part(PrimitiveType.Cube, go.transform, Vector3.zero, Random.insideUnitSphere * 180f,
                    new Vector3(0.03f, 0.018f, 0.004f), color, "Bit").transform;
                // Mostly upward and outward, like a party popper
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.6f;
                fx._velocity[i] = dir.normalized * speed * Random.Range(0.6f, 1.2f);
                fx._spin[i] = Random.insideUnitSphere * 720f;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;
            if (_time >= Lifetime)
            {
                Destroy(gameObject);
                return;
            }

            float shrink = Mathf.Clamp01((Lifetime - _time) / 0.5f);
            for (int i = 0; i < _bits.Length; i++)
            {
                _velocity[i] += Vector3.down * Gravity * dt;
                _velocity[i] *= Mathf.Exp(-Drag * dt);
                _bits[i].position += _velocity[i] * dt;
                _bits[i].Rotate(_spin[i] * dt, Space.Self);
                _bits[i].localScale = new Vector3(0.03f, 0.018f, 0.004f) * shrink;
            }
        }
    }
}
