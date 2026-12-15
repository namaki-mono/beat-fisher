using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>The cartoony "!" that pops up over the bobber when a fish bites.</summary>
    internal class ExclamationPopup : MonoBehaviour
    {
        private const float Height = 0.55f;     // above the bobber
        private const float Size = 0.6f;
        private const float PopDuration = 0.3f;
        private const float HideDuration = 0.15f;

        private static readonly Color Yellow = new Color(1f, 0.85f, 0.15f);

        private Transform _visual;
        private Transform _target;
        private float _time;
        private bool _hiding;

        public static ExclamationPopup Create(Transform parent)
        {
            var go = new GameObject("Exclamation");
            go.transform.SetParent(parent, false);
            go.AddComponent<Billboard>();
            var popup = go.AddComponent<ExclamationPopup>();

            popup._visual = new GameObject("Visual").transform;
            popup._visual.SetParent(go.transform, false);
            var bar = MeshUtil.Part(PrimitiveType.Capsule, popup._visual, new Vector3(0f, 0.17f, 0f), Vector3.zero, new Vector3(0.11f, 0.13f, 0.11f), Yellow, "Bar");
            var dot = MeshUtil.Part(PrimitiveType.Sphere, popup._visual, new Vector3(0f, -0.06f, 0f), Vector3.zero, Vector3.one * 0.1f, Yellow, "Dot");
            // A little glow so it reads from across the lake
            var glow = MaterialFactory.Glowing(Yellow, 0.35f);
            bar.GetComponent<MeshRenderer>().sharedMaterial = glow;
            dot.GetComponent<MeshRenderer>().sharedMaterial = glow;

            go.SetActive(false);
            return popup;
        }

        public void Show(Transform target)
        {
            _target = target;
            _time = 0f;
            _hiding = false;
            gameObject.SetActive(true);
            Update();
        }

        public void Hide()
        {
            if (!gameObject.activeSelf || _hiding) return;
            _hiding = true;
            _time = 0f;
        }

        private void Update()
        {
            _time += Time.deltaTime;
            if (_target != null)
                transform.position = _target.position + Vector3.up * Height;

            float scale;
            if (_hiding)
            {
                float t = Mathf.Clamp01(_time / HideDuration);
                scale = 1f - t;
                if (t >= 1f)
                {
                    gameObject.SetActive(false);
                    return;
                }
            }
            else
            {
                // Overshoot pop-in, then a gentle wobble while it waits
                float t = Mathf.Clamp01(_time / PopDuration);
                scale = t < 1f ? EaseOutBack(t) : 1f + Mathf.Sin(_time * 14f) * 0.04f;
            }

            _visual.localScale = Vector3.one * Size * scale;
            _visual.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(_time * 9f) * 8f);
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 2.2f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
    }
}
