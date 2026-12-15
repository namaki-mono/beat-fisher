using TMPro;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// A small world-space readout of the numbers that matter for tuning VR feel (cast speed, hook flick, tilt),
    /// floating front-left of the player like a scoreboard. Toggled by the Debug Overlay setting.
    /// </summary>
    internal class DebugOverlay : MonoBehaviour
    {
        private static readonly Vector3 Position = new Vector3(-0.85f, 1.35f, 1.1f);

        private static readonly Color PanelColor = new Color(0.04f, 0.13f, 0.22f);
        private const float PanelPadding = 0.04f;
        private const float PanelDepth = 0.005f;

        private TextMeshPro _text;
        private Transform _panel;

        public static DebugOverlay Create(Transform parent)
        {
            var text = FloatingText.CreateText(parent, "", Color.white, 0.55f);
            if (text == null) return null;
            text.gameObject.name = "DebugOverlay";
            text.alignment = TextAlignmentOptions.TopLeft;
            text.fontStyle = FontStyles.Normal;
            text.rectTransform.sizeDelta = new Vector2(1.1f, 0.7f);
            text.transform.position = Position;
            // Face the player standing at the origin
            var away = Position - new Vector3(0f, Position.y, 0f);
            text.transform.rotation = Quaternion.LookRotation(away, Vector3.up);

            var overlay = text.gameObject.AddComponent<DebugOverlay>();
            overlay._text = text;

            // Dark backing panel just behind the text (+Z is away from the player), sized to the text each update
            var panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(panel.GetComponent<Collider>());
            panel.name = "Panel";
            panel.transform.SetParent(text.transform, false);
            panel.GetComponent<MeshRenderer>().sharedMaterial = MaterialFactory.Opaque(PanelColor);
            overlay._panel = panel.transform;
            return overlay;
        }

        public void Show(bool visible)
        {
            if (gameObject.activeSelf != visible)
                gameObject.SetActive(visible);
        }

        public void SetText(string text)
        {
            if (_text.text == text) return;
            _text.text = text;
            _text.ForceMeshUpdate();

            var bounds = _text.textBounds;
            _panel.localPosition = new Vector3(bounds.center.x, bounds.center.y, PanelDepth);
            _panel.localScale = new Vector3(bounds.size.x + PanelPadding * 2f, bounds.size.y + PanelPadding * 2f, 1f);
        }
    }
}
