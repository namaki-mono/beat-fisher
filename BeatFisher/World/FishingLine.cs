using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>A thin line from the rod tip to the bobber that sags with slack.</summary>
    internal class FishingLine : MonoBehaviour
    {
        private const int Points = 20;
        private const float Width = 0.004f;

        private LineRenderer _line;
        private Transform _tip;
        private Bobber _bobber;

        /// <summary>How much the line droops, as a fraction of its length.</summary>
        public float Slack { get; set; }

        public static FishingLine Create(Transform parent, Transform tip, Bobber bobber)
        {
            var go = new GameObject("FishingLine");
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<FishingLine>();
            line._tip = tip;
            line._bobber = bobber;
            line._line = go.AddComponent<LineRenderer>();
            line._line.positionCount = Points;
            line._line.useWorldSpace = true;
            line._line.widthMultiplier = Width;
            line._line.numCapVertices = 0;
            line._line.sharedMaterial = MaterialFactory.Transparent();
            line._line.startColor = line._line.endColor = Color.white;
            line.SetColor(new Color(0.95f, 0.95f, 0.95f));
            return line;
        }

        /// <summary>Tints the line (its cosmetic).</summary>
        public void SetColor(Color color) => RodGuides.Tint(_line, color);

        private void LateUpdate()
        {
            Vector3 a = _tip.position;
            Vector3 b = _bobber.LineAttach;
            float sag = Vector3.Distance(a, b) * Slack;
            Vector3 control = (a + b) * 0.5f + Vector3.down * sag;

            for (int i = 0; i < Points; i++)
            {
                float t = i / (float)(Points - 1);
                // Quadratic Bezier, never dipping below the water
                Vector3 p = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * control + t * t * b;
                p.y = Mathf.Max(p.y, Lake.SurfaceY + 0.002f);
                _line.SetPosition(i, p);
            }
        }
    }
}
