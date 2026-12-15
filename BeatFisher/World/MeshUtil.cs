using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>Procedural meshes and primitive helpers for the placeholder art.</summary>
    internal static class MeshUtil
    {
        private static readonly Vector3 LightDir = new Vector3(-0.4f, 1f, -0.5f).normalized;

        /// <summary>Flat ellipse in the XZ plane (facing up), with a radial color gradient.</summary>
        public static Mesh Ellipse(float radiusX, float radiusZ, int segments, Color center, Color edge)
        {
            var vertices = new Vector3[segments + 1];
            var colors = new Color[segments + 1];
            var triangles = new int[segments * 3];

            vertices[0] = Vector3.zero;
            colors[0] = center;
            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                vertices[i + 1] = new Vector3(Mathf.Cos(a) * radiusX, 0f, Mathf.Sin(a) * radiusZ);
                colors[i + 1] = edge;

                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % segments + 1;
                triangles[i * 3 + 2] = i + 1;
            }

            return Build("Ellipse", vertices, colors, triangles);
        }

        /// <summary>Flat disc in the XZ plane with a wedge cut out (a lily pad), facing up.</summary>
        public static Mesh Notched(float radius, int segments, float notchDegrees, Color center, Color edge)
        {
            float start = notchDegrees / 2f * Mathf.Deg2Rad;
            float sweep = (360f - notchDegrees) * Mathf.Deg2Rad;
            var vertices = new Vector3[segments + 2];
            var colors = new Color[segments + 2];
            var triangles = new int[segments * 3];

            vertices[0] = Vector3.zero;
            colors[0] = center;
            for (int i = 0; i <= segments; i++)
            {
                float a = start + sweep * i / segments;
                vertices[i + 1] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                colors[i + 1] = edge;
            }
            for (int i = 0; i < segments; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 2;
                triangles[i * 3 + 2] = i + 1;
            }
            return Build("Notched", vertices, colors, triangles);
        }

        /// <summary>Flat elliptical ring in the XZ plane (facing up).</summary>
        public static Mesh Ring(float innerX, float innerZ, float outerX, float outerZ, int segments, Color inner, Color outer)
        {
            var vertices = new Vector3[segments * 2];
            var colors = new Color[segments * 2];
            var triangles = new int[segments * 6];

            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                vertices[i * 2] = new Vector3(cos * innerX, 0f, sin * innerZ);
                vertices[i * 2 + 1] = new Vector3(cos * outerX, 0f, sin * outerZ);
                colors[i * 2] = inner;
                colors[i * 2 + 1] = outer;

                int next = (i + 1) % segments;
                int t = i * 6;
                triangles[t] = i * 2;
                triangles[t + 1] = next * 2;
                triangles[t + 2] = i * 2 + 1;
                triangles[t + 3] = i * 2 + 1;
                triangles[t + 4] = next * 2;
                triangles[t + 5] = next * 2 + 1;
            }

            return Build("Ring", vertices, colors, triangles);
        }

        /// <summary>
        /// Creates a primitive with its collider removed, a cartoon-shaded copy of its mesh
        /// (lighting baked into vertex colors) and an opaque material of the given color.
        /// </summary>
        public static GameObject Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 scale, Color color, string name = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = name ?? type.ToString();
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = scale;

            var filter = go.GetComponent<MeshFilter>();
            filter.sharedMesh = Shaded(filter.sharedMesh, color);
            go.GetComponent<MeshRenderer>().sharedMaterial = MaterialFactory.Opaque(color);
            return go;
        }

        private static Mesh Shaded(Mesh source, Color color)
        {
            var mesh = Object.Instantiate(source);
            var normals = mesh.normals;
            var colors = new Color[normals.Length];
            for (int i = 0; i < normals.Length; i++)
            {
                // Two-step toon ramp
                float ndl = Vector3.Dot(normals[i], LightDir);
                float shade = ndl > 0.2f ? 1f : 0.72f;
                colors[i] = new Color(color.r * shade, color.g * shade, color.b * shade, color.a);
            }
            mesh.colors = colors;
            return mesh;
        }

        private static Mesh Build(string name, Vector3[] vertices, Color[] colors, int[] triangles)
        {
            var mesh = new Mesh { name = name, vertices = vertices, colors = colors, triangles = triangles };
            var normals = new Vector3[vertices.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A flat white four-point star (a water glint), lying in XZ with radius 1.</summary>
        public static Mesh Star()
        {
            // Four thin points around a center
            var vertices = new Vector3[9];
            var colors = new Color[9];
            vertices[0] = Vector3.zero;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                float r = i % 2 == 0 ? 1f : 0.18f;
                vertices[i + 1] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }
            for (int i = 0; i < 9; i++) colors[i] = Color.white;
            var triangles = new int[24];
            for (int i = 0; i < 8; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % 8 + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            return Build("Glint", vertices, colors, triangles);
        }

        public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
    }
}
