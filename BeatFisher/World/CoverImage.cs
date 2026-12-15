using BeatSaberMarkupLanguage;
using HMUI;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// A map cover in the world (on the hooked fish, the trophy plaque, the aquarium fish), drawn as a UI image on a tiny
    /// world-space canvas with the game's no-glow UI material. No game shader draws a texture without glowing: the
    /// 'BeatSaber/Unlit' the world uses comes from another mod and is missing on 1.44.1 and on plain installs, where
    /// covers came out white. The UI material is the game's own on every version. Faces -Z like a Unity quad.
    /// It must be an <see cref="ImageView"/> on a canvas with the TexCoord1/TexCoord2 shader channels and a
    /// CurvedCanvasSettings (radius 0), as BSML's FloatingScreen does: the material's shader reads curve data from those
    /// channels, and without them the cover came out squeezed into half its width.
    /// </summary>
    internal class CoverImage : MonoBehaviour
    {
        private const float CanvasUnits = 100f;

        private ImageView _image;
        private Sprite _sprite;

        public static CoverImage Create(Transform parent, Vector3 localPosition, Vector3 localEuler, float size, string name = "Cover")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            // Set up like BSML's FloatingScreen, where this material draws correctly: the game's UI shader reads curve data
            // from two extra UV channels, which ImageView fills from CurvedCanvasSettings (radius 0 = flat). Without them it
            // read zeros and squeezed the cover into the left half of its rect.
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
            go.AddComponent<CurvedCanvasSettings>().SetRadius(0f);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(CanvasUnits, CanvasUnits);
            rect.localPosition = localPosition;
            rect.localEulerAngles = localEuler;
            rect.localScale = Vector3.one * (size / CanvasUnits);

            var imageGo = new GameObject("Image", typeof(RectTransform));
            imageGo.transform.SetParent(go.transform, false);
            var imageRect = (RectTransform)imageGo.transform;
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.one;
            imageRect.sizeDelta = Vector2.zero;

            var cover = go.AddComponent<CoverImage>();
            cover._image = imageGo.AddComponent<ImageView>();
            cover._image.raycastTarget = false;
            return cover;
        }

        /// <summary>Shows a cover, or a flat <paramref name="placeholder"/> card when there's none.</summary>
        public void Set(Texture texture, Color placeholder)
        {
            // Fetched on use: BSML builds it from the menu's Solo button, which may not exist when the world is built
            ApplyMaterial();

            if (!_loggedShape)
            {
                // Once: the image's real shape, so a squeezed cover can be told apart from a wrong rect
                _loggedShape = true;
                var corners = new Vector3[4];
                _image.rectTransform.GetWorldCorners(corners);
                Plugin.Log.Debug($"Cover shape: {(corners[3] - corners[0]).magnitude:0.000} m wide × {(corners[1] - corners[0]).magnitude:0.000} m tall.");
            }

            ReleaseSprite();
            if (texture is Texture2D texture2D)
            {
                _sprite = Sprite.Create(texture2D, new Rect(0f, 0f, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f), 100f);
                _image.sprite = _sprite;
                _image.color = Color.white;
            }
            else
            {
                _image.sprite = Utilities.ImageResources.WhitePixel;
                _image.color = placeholder;
            }
        }

        /// <summary>True once the image has the no-glow material (the default UI material glows under bloom).</summary>
        private bool HasNoGlow => _image.material != null && _image.material != _image.defaultMaterial;

        private void ApplyMaterial()
        {
            if (!HasNoGlow) _image.material = FlatNoGlow() ?? _image.material;
        }

        // A placeholder set before the menu's Solo button exists has no NoGlowMat yet: keep trying until it does
        private void Update()
        {
            if (!HasNoGlow) ApplyMaterial();
        }

        private static Material _flatNoGlow;
        private static bool _loggedShape;

        /// <summary>
        /// BSML's NoGlowMat without the curved-screen variant or rect clipping, neither of which fits a flat cover in the world.
        /// </summary>
        private static Material FlatNoGlow()
        {
            if (_flatNoGlow != null) return _flatNoGlow;
            var source = Utilities.ImageResources.NoGlowMat;
            if (source == null) return null;
            _flatNoGlow = new Material(source) { name = "BeatFisher_CoverNoGlow" };
            Plugin.Log.Debug($"Cover material: shader '{source.shader.name}', keywords [{string.Join(", ", source.shaderKeywords)}]; turning off CURVED and UNITY_UI_CLIP_RECT.");
            _flatNoGlow.DisableKeyword("CURVED");
            // BSML copies NoGlowMat from the Solo button, which sits in a clipping mask. Covers never clip, so rect clipping
            // goes too. (Both are precautions: the half-width covers came from the canvas setup, see Create.)
            _flatNoGlow.DisableKeyword("UNITY_UI_CLIP_RECT");
            if (_flatNoGlow.HasProperty("_ClipRect"))
                _flatNoGlow.SetVector("_ClipRect", new Vector4(-1e6f, -1e6f, 1e6f, 1e6f));
            return _flatNoGlow;
        }

        /// <summary>Frees the shared material with the world (<see cref="Core.FishingWorld"/> calls it).</summary>
        public static void ClearCache()
        {
            if (_flatNoGlow != null) Destroy(_flatNoGlow);
            _flatNoGlow = null;
        }

        private void ReleaseSprite()
        {
            if (_sprite != null) Destroy(_sprite);
            _sprite = null;
        }

        private void OnDestroy() => ReleaseSprite();
    }
}
