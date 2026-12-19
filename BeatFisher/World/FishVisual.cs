using BeatFisher.Content;
using BeatFisher.BeatSaver;
using BeatFisher.Fish;
using TMPro;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// The caught fish dangling on the hook: a cartoon fish tinted to match its map, with the map's cover
    /// art on its side and the song title above it. Faces the player while it wiggles.
    /// </summary>
    internal class FishVisual : MonoBehaviour
    {
        private const float HangBelowBobber = 0.12f;
        private static readonly Color Belly = new Color(0.98f, 0.95f, 0.85f);
        private static readonly string GotAwayColor = "#cfe8ff";

        private Transform _body;
        private Transform _tail;
        private Transform _content;
        private MeshRenderer[] _tinted;
        private CoverImage _cover;
        private TextMeshPro _label;

        private Transform _bobber;
        private Transform _parentRoot;
        private float _size = 1f;
        private float _time;
        // Flight: an arc from one point to another (release, leap, stow)
        private bool _flying;
        private Vector3 _flightFrom;
        private Vector3 _flightTo;
        private float _flightDuration;
        private float _flightArc;
        private bool _flightShrinks;
        private bool _flightSplashes;

        /// <summary>Raised when a released or leaping fish lands in the lake.</summary>
        public event System.Action<Vector3> Splashed;
        /// <summary>Raised when a flight ends (after <see cref="Splashed"/>, if it splashed). The fish is hidden.</summary>
        public event System.Action FlightFinished;

        public static FishVisual Create(Transform parent)
        {
            var go = new GameObject("CaughtFish");
            go.transform.SetParent(parent, false);
            go.AddComponent<Billboard>();
            var fish = go.AddComponent<FishVisual>();
            fish._parentRoot = parent;
            fish.Build();
            go.SetActive(false);
            return fish;
        }

        private void Build()
        {
            // Hanging nose-down from the hook. Billboard +Z points away from the player, so the cover goes on -Z.
            _content = new GameObject("Content").transform;
            _content.SetParent(transform, false);
            _content.localEulerAngles = new Vector3(0f, 0f, 90f);

            _body = MeshUtil.Part(PrimitiveType.Sphere, _content, Vector3.zero, Vector3.zero, new Vector3(0.36f, 0.22f, 0.1f), Color.white, "Body").transform;
            var belly = MeshUtil.Part(PrimitiveType.Sphere, _content, new Vector3(0f, -0.04f, 0f), Vector3.zero, new Vector3(0.3f, 0.14f, 0.095f), Belly, "Belly");
            _tail = new GameObject("TailPivot").transform;
            _tail.SetParent(_content, false);
            _tail.localPosition = new Vector3(-0.17f, 0f, 0f);
            var tail = MeshUtil.Part(PrimitiveType.Cube, _tail, new Vector3(-0.05f, 0f, 0f), new Vector3(0f, 0f, 45f), new Vector3(0.1f, 0.1f, 0.025f), Color.white, "Tail");
            var fin = MeshUtil.Part(PrimitiveType.Cube, _content, new Vector3(0f, 0.11f, 0f), new Vector3(0f, 0f, 30f), new Vector3(0.08f, 0.06f, 0.02f), Color.white, "Fin");
            MeshUtil.Part(PrimitiveType.Sphere, _content, new Vector3(0.12f, 0.03f, -0.045f), Vector3.zero, Vector3.one * 0.035f, Color.white, "EyeWhite");
            MeshUtil.Part(PrimitiveType.Sphere, _content, new Vector3(0.125f, 0.03f, -0.058f), Vector3.zero, Vector3.one * 0.018f, Color.black, "Pupil");
            _tinted = new[] { _body.GetComponent<MeshRenderer>(), tail.GetComponent<MeshRenderer>(), fin.GetComponent<MeshRenderer>() };

            // Cover art "badge" on the fish's side, with a white rim
            MeshUtil.Part(PrimitiveType.Cube, _content, new Vector3(-0.01f, 0.005f, -0.048f), Vector3.zero, new Vector3(0.155f, 0.155f, 0.004f), Color.white, "CoverRim");
            // Rotated to undo the nose-down roll so the art is upright
            _cover = CoverImage.Create(_content, new Vector3(-0.01f, 0.005f, -0.051f), new Vector3(0f, 0f, -90f), 0.14f);

            _label = FloatingText.CreateText(transform, "", Color.white, 1.4f);
            if (_label != null)
                _label.transform.localPosition = new Vector3(0f, -0.4f, 0f);
        }

        /// <summary>Hangs the fish for <paramref name="pondFish"/> under the bobber.</summary>
        /// <param name="newLabel">"NEW SPECIES!" / "NEW!" / "Caught!" (a repeat) after the species name (gold unless it has its own color), or null.</param>
        public void Show(PondFish pondFish, Transform bobber, string newLabel)
        {
            Dress(pondFish);
            _bobber = bobber;
            _flying = false;
            _time = 0f;

            if (_label != null)
            {
                var trait = pondFish.Profile.Trait;
                string traitName = trait == FishTrait.None ? "" : FishTraits.Colored(trait) + " ";
                string species = pondFish.Species == null ? (trait == FishTrait.None ? "" : "  ·  " + FishTraits.Colored(trait)) :
                    $"  ·  {traitName}<color=#ffd9f0>{pondFish.Species.Name}</color>" + (newLabel != null ? $" <color=#ffd166>{newLabel}</color>" : "");
                _label.text = $"{UI.MapInfoText.Escape(pondFish.SongName)}\n<size=65%><color=#cfe8ff>{UI.MapInfoText.Escape(pondFish.Map.Metadata?.SongAuthorName)} [{UI.MapInfoText.Escape(pondFish.Mapper)}]</color>\n{FishSize.Label(pondFish.Profile.WeightKg)}{species}</size>";
                // Below the fish, clear of the line and bobber above it (three lines, so a little lower)
                _label.transform.localPosition = new Vector3(0f, -(0.2f + 0.3f * _size), 0f);
            }

            gameObject.SetActive(true);
            LateUpdate();
        }

        /// <summary>Tosses the hooked fish back into the lake.</summary>
        public void Release(Vector3 lakePoint)
        {
            if (!gameObject.activeSelf) return;
            if (_label != null) _label.text = "";
            Fly(transform.position, lakePoint, 0.9f, 1.2f, shrink: false, splash: true);
        }

        /// <summary>Pops the hooked fish into the player's (imaginary) bucket.</summary>
        public void Stow(Vector3 bucket)
        {
            if (!gameObject.activeSelf) return;
            if (_label != null) _label.text = "";
            Fly(transform.position, bucket, 0.5f, 0.35f, shrink: true, splash: false);
        }

        /// <summary>"The one that got away": the fish leaps out of the water once, showing its map, and dives back in.</summary>
        public void Leap(PondFish pondFish, Vector3 from, Vector3 to)
        {
            Dress(pondFish);
            _bobber = null;
            if (_label != null)
            {
                _label.text = $"<size=70%><color={GotAwayColor}>{Loc.Get("BF_POP_ONE_THAT_GOT_AWAY")}</color></size>\n{UI.MapInfoText.Escape(pondFish.SongName)}";
                _label.transform.localPosition = new Vector3(0f, 0.25f + 0.25f * _size, 0f);
            }
            gameObject.SetActive(true);
            Fly(from, to, 1.6f, 1.3f, shrink: false, splash: true);
        }

        public void HideImmediate()
        {
            _flying = false;
            gameObject.SetActive(false);
        }

        private void Dress(PondFish pondFish)
        {
            // Heavier fish look bigger
            _size = FishSize.ModelScale(pondFish.Profile.WeightKg);
            _content.localScale = Vector3.one * _size;

            var tint = pondFish.Profile.Trait == FishTrait.Golden
                ? MaterialFactory.Glowing(FishTraits.Color(FishTrait.Golden), 0.3f)
                : MaterialFactory.Opaque(pondFish.CoverColor);
            foreach (var r in _tinted)
                r.sharedMaterial = tint;

            _cover.Set(pondFish.Cover, Color.white);
        }

        private void Fly(Vector3 from, Vector3 to, float duration, float arc, bool shrink, bool splash)
        {
            _flying = true;
            _time = 0f;
            _flightFrom = from;
            _flightTo = to;
            _flightDuration = duration;
            _flightArc = arc;
            _flightShrinks = shrink;
            _flightSplashes = splash;
            transform.position = from;
        }

        private void LateUpdate()
        {
            _time += Time.deltaTime;

            if (_flying)
            {
                float t = Mathf.Clamp01(_time / _flightDuration);
                transform.position = Vector3.Lerp(_flightFrom, _flightTo, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * _flightArc);
                _content.localEulerAngles = new Vector3(0f, 0f, 90f + t * 540f);
                _content.localScale = Vector3.one * _size * (_flightShrinks ? 1f - t : 1f);
                _tail.localEulerAngles = new Vector3(0f, Mathf.Sin(_time * 20f) * 35f, 0f);
                if (t >= 1f)
                {
                    _flying = false;
                    gameObject.SetActive(false);
                    _content.localScale = Vector3.one * _size;
                    if (_flightSplashes) Splashed?.Invoke(_flightTo);
                    FlightFinished?.Invoke();
                }
                return;
            }

            if (_bobber != null)
                transform.position = _bobber.position + Vector3.down * (HangBelowBobber + 0.18f * _size);

            // Happy wiggle
            _content.localEulerAngles = new Vector3(0f, Mathf.Sin(_time * 3f) * 15f, 90f + Mathf.Sin(_time * 7f) * 12f);
            _tail.localEulerAngles = new Vector3(0f, Mathf.Sin(_time * 16f) * 30f, 0f);
        }
    }
}
