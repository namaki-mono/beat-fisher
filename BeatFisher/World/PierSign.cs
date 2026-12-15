using BeatFisher.Content;
using TMPro;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// The angler's level, title and XP bar, painted onto a dock plank out in front of the player:
    /// a glance down shows how close the next level is. The bar fills up as XP pops in.
    /// </summary>
    internal class PierSign : MonoBehaviour
    {
        // On the second plank from the dock's end (z 1.67–2.03; the dock top is y 0.045)
        private static readonly Vector3 Center = new Vector3(0f, 0.048f, 1.85f);
        private const float BarWidth = 0.7f;
        private const float BarDepth = 0.036f;
        // Long titles shrink to fit inside the dock's side beams
        private const float TitleWidth = 1.3f;
        private const float TitleZ = 0.09f;
        private const float FillSpeed = 0.8f;   // bar widths per second

        private static readonly Color Paint = new Color(0.98f, 0.93f, 0.8f);
        private static readonly Color TitleHex = new Color(1f, 0.82f, 0.4f);
        private static readonly Color TrackColor = new Color(0.3f, 0.19f, 0.1f);
        private static readonly Color FillColor = new Color(0.55f, 0.9f, 1f);

        private TextMeshPro _title;
        private TextMeshPro _xp;
        private Transform _track;
        private Transform _fill;

        // What the angler has, and what the sign shows on its way there
        private bool _freePlay;
        private int _level = 1;
        private string _titleName = "";
        private int _into;
        private int _need = 1;
        private int _shownLevel = -1;
        private float _shown;
        private bool _dirty = true;

        public static PierSign Create(Transform parent)
        {
            var go = new GameObject("PierSign");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Center;
            return go.AddComponent<PierSign>();
        }

        /// <summary>Shows the angler's progress; the bar runs up to it (through any level ups) rather than jumping.</summary>
        public void Set(int level, string title, int xpIntoLevel, int xpForNextLevel)
        {
            _freePlay = false;
            _level = level;
            _titleName = title;
            _into = xpIntoLevel;
            _need = Mathf.Max(1, xpForNextLevel);
            if (_shownLevel < 0 || _shownLevel > level) SnapToTarget();
            _dirty = true;
        }

        /// <summary>Free Play earns nothing: the plank just says which mode this is.</summary>
        public void SetFreePlay()
        {
            _freePlay = true;
            _shownLevel = -1;
            _dirty = true;
        }

        private float Target => Mathf.Clamp01((float)_into / _need);

        private void SnapToTarget()
        {
            _shownLevel = _level;
            _shown = Target;
        }

        private bool Build()
        {
            if (_title != null) return true;
            _title = Flat(FloatingText.CreateText(transform, "", Paint, 1.9f), TitleZ);
            if (_title == null) return false;
            _title.rectTransform.sizeDelta = new Vector2(TitleWidth, 0.25f);
            _title.enableAutoSizing = true;
            _title.fontSizeMin = 1.1f;
            _title.fontSizeMax = 1.9f;
            _xp = Flat(FloatingText.CreateText(transform, "", Paint, 1.2f), -0.085f);

            _track = MeshUtil.Part(PrimitiveType.Cube, transform, Vector3.zero, Vector3.zero, new Vector3(BarWidth + 0.02f, 0.002f, BarDepth + 0.016f), TrackColor, "Track").transform;
            _fill = MeshUtil.Part(PrimitiveType.Cube, transform, new Vector3(0f, 0.001f, 0f), Vector3.zero, new Vector3(BarWidth, 0.002f, BarDepth), FillColor, "Fill").transform;
            return true;
        }

        /// <summary>Lays text flat on the plank, its top edge away from the player so it reads from where they stand.</summary>
        private TextMeshPro Flat(TextMeshPro text, float z)
        {
            if (text == null) return null;
            text.transform.localPosition = new Vector3(0f, 0.001f, z);
            text.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            text.fontStyle = FontStyles.Bold;
            return text;
        }

        private void Update()
        {
            if (!Build()) return;

            if (_freePlay)
            {
                if (!_dirty) return;
                _dirty = false;
                _title.text = $"<color=#7fe0ff>{Loc.Get("BF_UI_FREE_PLAY")}</color>";
                _title.transform.localPosition = new Vector3(0f, 0.001f, 0f);   // alone on the plank: centered
                _xp.text = "";
                _track.gameObject.SetActive(false);
                _fill.gameObject.SetActive(false);
                return;
            }

            // Run the bar up to the target, filling and emptying once per level gained
            bool moving = _shownLevel < _level || !Mathf.Approximately(_shown, Target);
            if (moving)
            {
                float goal = _shownLevel < _level ? 1f : Target;
                _shown = Mathf.MoveTowards(_shown, goal, FillSpeed * Time.deltaTime);
                if (_shownLevel < _level && _shown >= 1f)
                {
                    _shownLevel++;
                    _shown = 0f;
                }
                _dirty = true;
            }
            if (!_dirty) return;
            _dirty = false;

            _title.transform.localPosition = new Vector3(0f, 0.001f, TitleZ);
            _track.gameObject.SetActive(true);
            _fill.gameObject.SetActive(_shown > 0.001f);
            _fill.localScale = new Vector3(BarWidth * _shown, 0.002f, BarDepth);
            _fill.localPosition = new Vector3(-BarWidth * (1f - _shown) / 2f, 0.001f, 0f);

            string title = _shownLevel == _level ? _titleName : Data.XpRules.TitleFor(_shownLevel);
            _title.text = Loc.Get("BF_UI_LEVEL_TITLE", ("level", _shownLevel), ("title", $"<color=#{ColorUtility.ToHtmlStringRGB(TitleHex)}>{title}</color>"));
            _xp.text = _shownLevel == _level ? Loc.Get("BF_PIER_XP", ("into", _into), ("need", _need)) : "";
        }
    }
}
