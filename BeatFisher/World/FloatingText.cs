using BeatSaberMarkupLanguage;
using TMPro;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>Short cartoon text ("Spooked!", "Hooked!") that pops up, floats upward and fades out.</summary>
    internal class FloatingText : MonoBehaviour
    {
        private const float DefaultLifetime = 1.4f;
        private const float RiseSpeed = 0.35f;

        private static Material _noGlowMaterial;

        private TextMeshPro _text;
        private Color _color;
        private float _time;
        private float _lifetime = DefaultLifetime;

        public static FloatingText Spawn(Transform parent, Vector3 position, string text, Color color, float size = 1f, float lifetime = DefaultLifetime)
        {
            var tmp = CreateText(parent, text, color, 3.5f * size);
            if (tmp == null) return null;
            tmp.transform.position = position;
            tmp.gameObject.AddComponent<Billboard>();

            var fx = tmp.gameObject.AddComponent<FloatingText>();
            fx._text = tmp;
            fx._color = color;
            fx._lifetime = lifetime;
            return fx;
        }

        /// <summary>
        /// Text that pops up, rises a little and then stays, bobbing gently, until <see cref="Dismiss"/> fades it out
        /// (e.g. the level-up banner). With <paramref name="tiltToPlayer"/> it also tilts toward the player's head,
        /// for text placed well below eye level.
        /// </summary>
        public static FloatingText SpawnHeld(Transform parent, Vector3 position, string text, Color color, float size = 1f, bool tiltToPlayer = false)
        {
            var fx = Spawn(parent, position, text, color, size, float.PositiveInfinity);
            if (fx == null) return null;
            fx._held = true;
            fx.GetComponent<Billboard>().Pitch = tiltToPlayer;
            return fx;
        }

        /// <summary>Fades held text out over a moment, then destroys it.</summary>
        public void Dismiss()
        {
            if (_fadeOut >= 0f) return;
            _fadeOut = 0f;
        }

        private const float HeldRise = 0.5f;   // seconds of rising before held text settles
        private const float FadeOutDuration = 0.5f;
        private bool _held;
        private float _fadeOut = -1f;
        private float _bobBase = float.NaN;

        /// <summary>World-space text in the game's font that doesn't bloom. Returns null if the font isn't available yet.</summary>
        public static TextMeshPro CreateText(Transform parent, string text, Color color, float fontSize)
        {
            var font = BeatSaberUI.MainTextFont;
            if (font == null) return null;

            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.font = font;
            // Setting the font loads its material into fontSharedMaterial. Never read font.material directly: it's a field
            // before Unity 6 (Beat Saber 1.40) and a property from Unity 6 (1.44), so one DLL can't bind to both.
            var noGlow = NoGlowMaterial(tmp.fontSharedMaterial);
            if (noGlow != null) tmp.fontSharedMaterial = noGlow;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold | FontStyles.Italic;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.color = color;
            return tmp;
        }

        public static void ClearCache()
        {
            if (_noGlowMaterial != null) Destroy(_noGlowMaterial);
            _noGlowMaterial = null;
        }

        /// <summary>A copy of the font's material that doesn't write alpha, so the text doesn't bloom. Null if there's nothing to copy.</summary>
        private static Material NoGlowMaterial(Material fontMaterial)
        {
            if (_noGlowMaterial != null) return _noGlowMaterial;
            if (fontMaterial == null) return null;

            _noGlowMaterial = new Material(fontMaterial) { name = "BeatFisher_TextNoGlow" };
            _noGlowMaterial.DisableKeyword("CURVED");
            if (_noGlowMaterial.HasProperty("_ColorMask"))
                _noGlowMaterial.SetFloat("_ColorMask", 14f);   // RGB only
            // Thin dark outline so light text stays readable over the bright water
            if (_noGlowMaterial.HasProperty("_OutlineWidth"))
            {
                _noGlowMaterial.EnableKeyword("OUTLINE_ON");
                _noGlowMaterial.SetFloat("_OutlineWidth", 0.2f);
                _noGlowMaterial.SetColor("_OutlineColor", new Color(0.05f, 0.1f, 0.2f, 1f));
            }
            return _noGlowMaterial;
        }

        private void Update()
        {
            _time += Time.deltaTime;
            if (_held)
            {
                UpdateHeld();
                return;
            }
            float t = _time / _lifetime;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            transform.position += Vector3.up * RiseSpeed * Time.deltaTime;
            float pop = t < 0.12f ? Mathf.Lerp(0.4f, 1.15f, t / 0.12f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((t - 0.12f) / 0.1f));
            transform.localScale = Vector3.one * pop;
            _text.color = new Color(_color.r, _color.g, _color.b, t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f);
        }

        private void UpdateHeld()
        {
            // Same pop as normal text, a short rise, then a slow bob in place
            float pop = _time < 0.17f ? Mathf.Lerp(0.4f, 1.15f, _time / 0.17f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((_time - 0.17f) / 0.14f));
            if (_time < HeldRise)
                transform.position += Vector3.up * RiseSpeed * Time.deltaTime;
            else
            {
                if (float.IsNaN(_bobBase)) _bobBase = transform.position.y;
                var p = transform.position;
                transform.position = new Vector3(p.x, _bobBase + Mathf.Sin((_time - HeldRise) * 1.6f) * 0.025f, p.z);
            }

            float alpha = 1f;
            if (_fadeOut >= 0f)
            {
                _fadeOut += Time.deltaTime;
                float f = Mathf.Clamp01(_fadeOut / FadeOutDuration);
                alpha = 1f - f;
                pop *= Mathf.Lerp(1f, 0.85f, f);
                if (f >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }
            }
            transform.localScale = Vector3.one * pop;
            _text.color = new Color(_color.r, _color.g, _color.b, alpha);
        }
    }
}
