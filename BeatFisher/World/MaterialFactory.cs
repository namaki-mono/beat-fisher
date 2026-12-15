using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// Creates and caches the materials used by the procedural placeholder art.
    /// Only shaders shipped with the game or Unity are used, never ones loaded by other mods.
    /// Beat Saber's bloom reads framebuffer alpha as glow, so materials are set up not to glow unless asked to.
    /// </summary>
    internal static class MaterialFactory
    {
        // Unlit, uses vertex colors (for baked toon shading and gradients), never glows. Not a game shader: another mod
        // (likely AssetBundleLoadingTools) loads it. Without it (1.44.1, plain installs) the world draws in flat colors.
        // Fallback: the game's note/neon shader with alpha 0 (flat color, no glow).
        private static readonly string[] OpaqueCandidates = { "BeatSaber/Unlit", "Custom/Glowing" };

        // Unlit flat color; _Color alpha is the bloom amount.
        private const string GlowingShader = "Custom/Glowing";

        // Alpha-blended; tint alpha fades the object.
        private static readonly string[] TransparentCandidates = { "BeatSaber/Transparent", "Sprites/Default" };

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int TintColorId = Shader.PropertyToID("_TintColor");

        private static readonly Dictionary<Color, Material> OpaqueCache = new Dictionary<Color, Material>();
        private static readonly Dictionary<Color, Material> GlowCache = new Dictionary<Color, Material>();
        private static Shader _opaqueShader;
        private static Material _transparent;

        /// <summary>The color property of the opaque and glowing materials (alpha = glow), for MaterialPropertyBlock tints.</summary>
        public static int OpaqueColorId => ColorId;

        /// <summary>The color property of the transparent material, for MaterialPropertyBlock tints.</summary>
        public static int TransparentTintId { get; private set; } = ColorId;

        /// <summary>Opaque, unlit, non-glowing material. Vertex colors multiply the color where supported.</summary>
        public static Material Opaque(Color color)
        {
            color.a = 0f;
            if (OpaqueCache.TryGetValue(color, out var cached) && cached != null)
                return cached;

            _opaqueShader = _opaqueShader ?? FindShader(OpaqueCandidates, "opaque");
            var mat = new Material(_opaqueShader) { name = $"BeatFisher_Opaque_{ColorUtility.ToHtmlStringRGB(color)}" };
            mat.SetColor(ColorId, color);
            OpaqueCache[color] = mat;
            return mat;
        }

        /// <summary>Opaque, unlit material that blooms by <paramref name="glow"/> (0–1).</summary>
        public static Material Glowing(Color color, float glow)
        {
            color.a = glow;
            if (GlowCache.TryGetValue(color, out var cached) && cached != null)
                return cached;

            var shader = TryFind(GlowingShader) ?? Opaque(color).shader;
            var mat = new Material(shader) { name = $"BeatFisher_Glow_{ColorUtility.ToHtmlStringRGBA(color)}" };
            mat.SetColor(ColorId, color);
            GlowCache[color] = mat;
            return mat;
        }

        // Map covers in the world don't use a material from here: no game shader draws a texture without glowing, so
        // they're UI images (CoverImage)

        private static bool SamplesTexture(Shader shader)
        {
            try
            {
                var probe = new Material(shader);
                bool result = probe.HasProperty("_MainTex");
                Object.Destroy(probe);
                return result;
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>Shared alpha-blended material. Tint per renderer via a MaterialPropertyBlock using <see cref="TransparentTintId"/>.</summary>
        public static Material Transparent()
        {
            if (_transparent != null)
                return _transparent;

            var shader = FindShader(TransparentCandidates, "transparent");
            _transparent = new Material(shader) { name = "BeatFisher_Transparent" };
            TransparentTintId = _transparent.HasProperty(TintColorId) ? TintColorId : ColorId;
            _transparent.SetColor(TransparentTintId, Color.white);
            return _transparent;
        }

        public static void Clear()
        {
            foreach (var mat in OpaqueCache.Values.Concat(GlowCache.Values))
                if (mat != null) Object.Destroy(mat);
            OpaqueCache.Clear();
            GlowCache.Clear();
            if (_transparent != null) Object.Destroy(_transparent);
            _transparent = null;
        }

        /// <summary>
        /// Says why a shader we prefer isn't usable, and which loaded shaders have similar names, so a new game version that
        /// renamed or dropped it can be fixed from one log.
        /// </summary>
        private static void LogMissing(string name)
        {
            var all = Resources.FindObjectsOfTypeAll<Shader>();
            var exact = Shader.Find(name) ?? all.FirstOrDefault(s => s.name == name);
            string why = exact == null ? "isn't loaded" : "is loaded but not supported here";
            string leaf = name.Substring(name.LastIndexOf('/') + 1);
            var similar = all.Select(s => s.name)
                .Where(n => n != name && (n.IndexOf(leaf, System.StringComparison.OrdinalIgnoreCase) >= 0 || n.StartsWith("BeatSaber/", System.StringComparison.Ordinal)))
                .Distinct().OrderBy(n => n).Take(30);
            Plugin.Log.Info($"Shader '{name}' {why} (game {Application.version}). Similar loaded shaders: {string.Join(", ", similar)}");
        }

        /// <summary>
        /// Once per session, every loaded shader (* = takes a texture), at debug level. Loaded shaders depend on the game
        /// version and on other installed mods, so this shows which ones are really the game's.
        /// </summary>
        private static void LogAllShaders()
        {
            if (_listedShaders) return;
            _listedShaders = true;
            var names = Resources.FindObjectsOfTypeAll<Shader>()
                .GroupBy(s => s.name).OrderBy(g => g.Key)
                .Select(g => SamplesTexture(g.First()) ? g.Key + "*" : g.Key);
            Plugin.Log.Debug($"Loaded shaders (game {Application.version}): {string.Join(", ", names)}");
        }

        private static bool _listedShaders;

        private static Shader TryFind(string name)
        {
            var shader = Shader.Find(name) ?? Resources.FindObjectsOfTypeAll<Shader>().FirstOrDefault(s => s.name == name);
            return shader != null && shader.isSupported ? shader : null;
        }

        private static Shader FindShader(string[] candidates, string purpose)
        {
            LogAllShaders();
            foreach (var name in candidates)
            {
                var shader = TryFind(name);
                if (shader != null)
                {
                    Plugin.Log.Info($"Using shader '{name}' for {purpose} materials.");
                    return shader;
                }
                LogMissing(name);
            }

            Plugin.Log.Warn($"No {purpose} shader candidate found; falling back to Sprites/Default.");
            return Shader.Find("Sprites/Default");
        }
    }
}
