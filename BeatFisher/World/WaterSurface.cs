using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// The lake's water: an elliptical ring-grid mesh whose vertex colors carry a deep-center / shallow-edge
    /// gradient plus slow, soft light bands that drift across the surface.
    /// Colors multiply the material color (the shallow water color), so 1 = shallow and lower = deeper.
    /// </summary>
    internal class WaterSurface : MonoBehaviour
    {
        private const int Segments = 96;
        private const int Rings = 14;

        private Mesh _mesh;
        private Color[] _colors;
        private Vector3[] _vertices;
        private float[] _depth;      // 0 at the center, 1 at the shore
        private float[] _angle;
        private Color _deepTint;

        public static WaterSurface Create(Transform parent, float radiusX, float radiusZ, Color deep, Color shallow)
        {
            var go = new GameObject("Water");
            go.transform.SetParent(parent, false);
            var water = go.AddComponent<WaterSurface>();
            water._deepTint = new Color(deep.r / shallow.r, deep.g / shallow.g, deep.b / shallow.b, 1f);
            water.Build(radiusX, radiusZ);
            go.AddComponent<MeshFilter>().sharedMesh = water._mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialFactory.Opaque(shallow);
            return water;
        }

        private void Build(float radiusX, float radiusZ)
        {
            int count = 1 + Segments * Rings;
            _vertices = new Vector3[count];
            _colors = new Color[count];
            _depth = new float[count];
            _angle = new float[count];
            var normals = new Vector3[count];
            var triangles = new int[Segments * 3 + (Rings - 1) * Segments * 6];

            _vertices[0] = Vector3.zero;
            for (int ring = 1; ring <= Rings; ring++)
            {
                float r = ring / (float)Rings;
                for (int s = 0; s < Segments; s++)
                {
                    float a = s / (float)Segments * Mathf.PI * 2f;
                    int i = Index(ring, s);
                    _vertices[i] = new Vector3(Mathf.Cos(a) * radiusX * r, 0f, Mathf.Sin(a) * radiusZ * r);
                    _depth[i] = r;
                    _angle[i] = a;
                }
            }
            for (int i = 0; i < count; i++) normals[i] = Vector3.up;

            int t = 0;
            for (int s = 0; s < Segments; s++)
            {
                triangles[t++] = 0;
                triangles[t++] = Index(1, (s + 1) % Segments);
                triangles[t++] = Index(1, s);
            }
            for (int ring = 1; ring < Rings; ring++)
            {
                for (int s = 0; s < Segments; s++)
                {
                    int n = (s + 1) % Segments;
                    int a = Index(ring, s), b = Index(ring, n), c = Index(ring + 1, s), d = Index(ring + 1, n);
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = c;
                    triangles[t++] = c; triangles[t++] = b; triangles[t++] = d;
                }
            }

            _mesh = new Mesh { name = "Water" };
            _mesh.MarkDynamic();
            _mesh.vertices = _vertices;
            _mesh.normals = normals;
            _mesh.triangles = triangles;
            UpdateColors(0f);
            _mesh.RecalculateBounds();
        }

        private static int Index(int ring, int segment) => 1 + (ring - 1) * Segments + segment;

        private void Update() => UpdateColors(Time.time);

        private void UpdateColors(float time)
        {
            for (int i = 0; i < _colors.Length; i++)
            {
                float r = _depth[i];
                var basis = Color.Lerp(_deepTint, Color.white, Mathf.Pow(r, 1.4f));

                // Two slow, crossing light bands; strongest in the shallows
                var p = _vertices[i];
                float bands = Mathf.Sin(p.x * 0.55f + p.z * 0.35f + time * 0.6f) * 0.5f
                            + Mathf.Sin(p.z * 0.8f - p.x * 0.25f - time * 0.45f + Mathf.Sin(_angle[i] * 3f)) * 0.5f;
                float light = 1f + bands * (0.035f + 0.05f * r);

                _colors[i] = new Color(Mathf.Clamp01(basis.r * light), Mathf.Clamp01(basis.g * light), Mathf.Clamp01(basis.b * light), 1f);
            }
            _mesh.colors = _colors;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
