using System;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BeatFisher.World
{
    /// <summary>
    /// Developer Mode tool: a grid of tiles over the lake, one per loaded game shader, each showing a checker texture
    /// multiplied by four corner vertex colors (red, yellow, green, blue). One look shows which shaders draw textures,
    /// use vertex colors and stay out of the bloom, which is what <see cref="MaterialFactory"/> needs on a new game version.
    /// </summary>
    internal static class ShaderTest
    {
        private static readonly string[] GamePrefixes = { "Custom/", "Legacy Shaders/", "Sprites/", "Standard", "Unlit/", "GUI/", "BeatSaber/" };
        private static readonly string[] Skip = { "Blit", "Bloom", "Skybox", "Depth", "Shadow", "GrabPass", "Displacement", "Volumetric", "Mask", "Instanced", "Pointer" };

        private const int Columns = 8;
        private const float TileSize = 0.3f;
        private const float ColumnSpacing = 0.6f;
        private const float RowSpacing = 0.55f;
        private static readonly Vector3 Center = new Vector3(0f, 1.7f, 3.4f);

        private static GameObject _root;
        private static Texture2D _texture;
        private static Mesh _quad;
        private static readonly System.Collections.Generic.List<Material> Materials = new System.Collections.Generic.List<Material>();
        private static int _pass;   // 0 off, 1 colors at alpha 0, 2 colors at alpha 1
        private static float Alpha => _pass == 2 ? 1f : 0f;

        /// <summary>
        /// Cycles: off → colors at alpha 0 (Beat Saber's "no glow") → colors at alpha 1 (opaque, for shaders that use
        /// alpha as opacity) → off.
        /// </summary>
        public static void Toggle(Transform worldRoot)
        {
            int next = (_pass + 1) % 3;
            Clear();
            _pass = next;
            if (_pass != 0) Show(worldRoot);
        }

        private static void Show(Transform worldRoot)
        {

            var shaders = Resources.FindObjectsOfTypeAll<Shader>()
                .Where(s => GamePrefixes.Any(p => s.name.StartsWith(p, StringComparison.Ordinal)) && !Skip.Any(k => s.name.Contains(k)))
                .GroupBy(s => s.name).Select(g => g.First()).OrderBy(s => s.name).ToList();

            _root = new GameObject("BeatFisher_ShaderTest");
            _root.transform.SetParent(worldRoot, false);
            _texture = _texture != null ? _texture : Checker();

            int rows = (shaders.Count + Columns - 1) / Columns;
            for (int i = 0; i < shaders.Count; i++)
            {
                int col = i % Columns, row = i / Columns;
                var pos = Center + new Vector3((col - (Columns - 1) / 2f) * ColumnSpacing, ((rows - 1) / 2f - row) * RowSpacing, 0f);
                Tile(i + 1, shaders[i], pos);
            }
            var header = FloatingText.CreateText(_root.transform, $"Shader test · color alpha {Alpha:0}", Color.white, 1.2f);
            if (header != null) header.transform.localPosition = Center + new Vector3(0f, (rows + 1) / 2f * RowSpacing, 0f);
            UiTile(Center + new Vector3(-(Columns / 2f + 0.5f) * ColumnSpacing, (rows - 1) / 2f * RowSpacing, 0f));
            Plugin.Log.Info($"Shader test, alpha {Alpha:0} (game {Application.version}): " + string.Join(", ", shaders.Select((s, i) => $"{i + 1} {s.name}")));
        }

        public static void Clear()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
            // Meshes, materials and textures made in code outlive their GameObjects
            foreach (var mat in Materials) if (mat != null) Object.Destroy(mat);
            Materials.Clear();
            if (_quad != null) Object.Destroy(_quad);
            _quad = null;
            if (_texture != null) Object.Destroy(_texture);
            _texture = null;
            _pass = 0;
        }

        private static void Tile(int number, Shader shader, Vector3 position)
        {
            try
            {
                var go = new GameObject($"Tile {number} {shader.name}");
                go.transform.SetParent(_root.transform, false);
                go.transform.localPosition = position;
                go.transform.localScale = Vector3.one * TileSize;
                go.AddComponent<MeshFilter>().sharedMesh = _quad = _quad != null ? _quad : ColoredQuad();

                var mat = new Material(shader) { name = "BeatFisher_ShaderTest" };
                Materials.Add(mat);
                if (mat.HasProperty("_MainTex")) mat.mainTexture = _texture;
                // Alpha 0 on Beat Saber's shaders means "don't glow"; others use alpha as opacity, hence the second pass
                foreach (string color in new[] { "_Color", "_TintColor" })
                    if (mat.HasProperty(color)) mat.SetColor(color, new Color(1f, 1f, 1f, Alpha));
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;

                var label = FloatingText.CreateText(_root.transform, $"{number}\n<size=70%>{shader.name}</size>", Color.white, 0.5f);
                if (label != null) label.transform.localPosition = position + new Vector3(0f, -TileSize / 2f - 0.07f, 0f);
            }
            catch (Exception ex)
            {
                Plugin.Log.Warn($"Shader test: tile {number} ({shader.name}) failed: {ex.Message}");
            }
        }

        /// <summary>
        /// The texture as a UI image on a small world-space canvas with the game's no-glow UI material (BSML's NoGlowMat,
        /// what the catch panel's cover uses): a cover that doesn't depend on any world shader. Uniform tint only.
        /// </summary>
        private static void UiTile(Vector3 position)
        {
            try
            {
                CoverImage.Create(_root.transform, position, Vector3.zero, TileSize, "Tile UI NoGlowMat").Set(_texture, Color.white);

                var label = FloatingText.CreateText(_root.transform, "UI\n<size=70%>NoGlowMat image</size>", Color.white, 0.5f);
                if (label != null) label.transform.localPosition = position + new Vector3(0f, -TileSize / 2f - 0.07f, 0f);
            }
            catch (Exception ex)
            {
                Plugin.Log.Warn($"Shader test: UI tile failed: {ex.Message}");
            }
        }

        /// <summary>A unit quad facing the player, with red / yellow / green / blue corners.</summary>
        private static Mesh ColoredQuad()
        {
            var mesh = new Mesh
            {
                name = "ShaderTestQuad",
                vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
                colors = new[] { Color.green, Color.blue, Color.red, Color.yellow },
                normals = Enumerable.Repeat(Vector3.back, 4).ToArray(),
                triangles = new[] { 0, 2, 1, 2, 3, 1 },
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A white and gray checker, so "draws the texture" is obvious even when vertex colors tint it.</summary>
        private static Texture2D Checker()
        {
            const int size = 64, cell = 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "BeatFisher_ShaderTestChecker" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = ((x / cell + y / cell) & 1) == 0 ? new Color32(255, 255, 255, 255) : new Color32(70, 70, 70, 255);
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }
    }
}
