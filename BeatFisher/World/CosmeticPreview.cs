using System;
using BeatFisher.Fish;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// The Customize panel's preview: the rod in use, leaning over with the bobber hanging from its tip, turning slowly
    /// to the left of the panel in front of a dark backdrop, dressed in the picked cosmetics.
    /// </summary>
    internal class CosmeticPreview : MonoBehaviour
    {
        // Left of the middle panel, between it and the player, so it never covers the rows being picked
        private static readonly Vector3 Position = new Vector3(-1.15f, 1.3f, 2.5f);
        private const float Size = 1.15f;
        private const float SpinDegreesPerSecond = 30f;
        private const float RodScale = 0.8f;
        private const float Lean = 40f;
        private const float HangLength = 0.3f;
        // The backdrop: a dark see-through card behind the model, always facing the player
        private static readonly Vector2 BackdropSize = new Vector2(0.95f, 1.1f);
        private const float BackdropBehind = 0.35f;
        private static readonly Color BackdropTint = new Color(0.02f, 0.06f, 0.12f, 0.6f);

        private Transform _spin;
        private Transform _rodGroup;
        private Transform _dockHolder;
        private Transform _dockModel;
        private object _dockShown;
        private Transform _rodHolder;
        private Transform _display;
        private RodType _displayed;
        private MeshRenderer _blank, _tipBead;
        private LineRenderer _rodLine;
        private MeshRenderer _top, _bottom;
        private Transform _bobber;
        private LineRenderer _line;

        public static CosmeticPreview Create(Transform root)
        {
            var go = new GameObject("CosmeticPreview");
            go.transform.SetParent(root, false);
            go.transform.localPosition = Position;
            go.transform.localScale = Vector3.one * Size;
            var preview = go.AddComponent<CosmeticPreview>();
            preview.Build();
            go.SetActive(false);
            return preview;
        }

        private void Build()
        {
            var facing = new GameObject("Backdrop").transform;
            facing.SetParent(transform, false);
            facing.gameObject.AddComponent<Billboard>();
            // A no-glow UI image: the fallback transparent shader (Sprites/Default, on installs without another mod's shaders)
            // writes alpha, which the bloom reads as glow, and the dark card came out white
            var card = CoverImage.Create(facing, new Vector3(0f, -0.04f, BackdropBehind), Vector3.zero, 1f, "Card");
            card.transform.localScale = Vector3.Scale(card.transform.localScale, new Vector3(BackdropSize.x, BackdropSize.y, 1f));
            card.Set(null, BackdropTint);

            _spin = new GameObject("Spin").transform;
            _spin.SetParent(transform, false);
            // The rod mode (Rod tab) and the dock mode (Dock tab: a tackle box or rod container) take turns on the turntable
            _rodGroup = new GameObject("RodGroup").transform;
            _rodGroup.SetParent(_spin, false);
            _dockHolder = new GameObject("Dock").transform;
            _dockHolder.SetParent(_spin, false);

            // The rod leans right from its butt, so the tip sits over to one side with room for the bobber below it
            float length = RodDisplay.Length * RodScale;
            Vector3 lean = Quaternion.Euler(0f, 0f, -Lean) * Vector3.up;
            Vector3 butt = new Vector3(-0.26f, -0.35f, 0f);
            _rodHolder = new GameObject("Rod").transform;
            _rodHolder.SetParent(_rodGroup, false);
            _rodHolder.localPosition = butt;
            _rodHolder.localRotation = Quaternion.Euler(0f, 0f, -Lean);
            _rodHolder.localScale = Vector3.one * RodScale;

            Vector3 tip = butt + lean * length;
            _bobber = new GameObject("Bobber").transform;
            _bobber.SetParent(_rodGroup, false);
            _bobber.localPosition = tip + Vector3.down * HangLength;
            (_top, _bottom) = Bobber.BuildModel(_bobber);

            _line = RodGuides.Line(new GameObject("Line"), 0.003f, false);
            _line.transform.SetParent(_rodGroup, false);
            _line.positionCount = 2;
            _line.SetPosition(0, tip);
            _line.SetPosition(1, _bobber.localPosition + Vector3.up * 0.07f);
        }

        /// <summary>Dresses the preview: the rod type (rebuilt if it changed), bobber colors, line, tip glow (null: none) and blank override.</summary>
        public void Show(RodType rod, Color top, Color bottom, Color line, Color? tipGlow, Color? blank)
        {
            if (rod != _displayed)
            {
                if (_display != null) Destroy(_display.gameObject);
                _display = RodDisplay.Build(_rodHolder, rod);
                _displayed = rod;
                _blank = _display.Find("Blank")?.GetComponent<MeshRenderer>();
                _tipBead = _display.Find("TipBead")?.GetComponent<MeshRenderer>();
                _rodLine = _display.GetComponentInChildren<LineRenderer>();
            }
            if (_blank != null) _blank.sharedMaterial = MaterialFactory.Opaque(blank ?? rod.Blank);
            if (_tipBead != null) _tipBead.sharedMaterial = tipGlow is Color c ? MaterialFactory.Glowing(c, 0.6f) : MaterialFactory.Opaque(Color.white);
            if (_rodLine != null) RodGuides.Tint(_rodLine, line);
            RodGuides.Tint(_line, line);
            _top.sharedMaterial = MaterialFactory.Opaque(top);
            _bottom.sharedMaterial = MaterialFactory.Opaque(bottom);
        }

        /// <summary>
        /// Shows a dock piece instead of the rod (a null item goes back to the rod): built by <paramref name="build"/> under a
        /// holder scaled by <paramref name="scale"/> and lowered by <paramref name="drop"/> (the models scale themselves as
        /// they bounce, so the holder carries the size). Rebuilt only when the item changes; a null build shows just the card.
        /// Returns the model shown (null for none).
        /// </summary>
        public Transform ShowDock(object item, Func<Transform, Transform> build, float scale, float drop)
        {
            _rodGroup.gameObject.SetActive(item == null);
            _dockHolder.gameObject.SetActive(item != null);
            if (item == null || Equals(item, _dockShown)) return _dockModel;
            if (_dockModel != null) Destroy(_dockModel.gameObject);
            _dockShown = item;
            _dockHolder.localScale = Vector3.one * scale;
            _dockHolder.localPosition = Vector3.up * drop;
            _dockModel = build?.Invoke(_dockHolder);
            if (_dockModel != null)
            {
                _dockModel.localPosition = Vector3.zero;
                _dockModel.localRotation = Quaternion.identity;
            }
            return _dockModel;
        }

        private void Update()
        {
            _spin.Rotate(Vector3.up, SpinDegreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
