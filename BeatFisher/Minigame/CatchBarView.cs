using System.Collections.Generic;
using BeatFisher.Content;
using BeatFisher.Fish;
using BeatFisher.Minigame.Perks.Views;
using BeatFisher.Minigame.Traits.Views;
using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Minigame
{
    /// <summary>
    /// The Stardew-style catch bar, floating beside the bobber and facing the player: a water track with
    /// the green catch zone and the fish icon, plus a progress meter alongside. Sized by distance so it
    /// reads the same whether the bobber is near or far. Perks and traits add their looks through their
    /// views (Perks/Views, Traits/Views).
    /// </summary>
    internal class CatchBarView : MonoBehaviour
    {
        // Local layout (meters before distance scaling). Billboard +Z points away from the player,
        // so more negative Z is closer to the viewer.
        private const float TrackHeight = 1.25f;
        private const float TrackWidth = 0.2f;
        private const float MeterWidth = 0.05f;
        private const float MeterGap = 0.1f;

        // Base size: bar height ≈ 20% of the distance to it, times the user's size setting
        private const float AngularSize = 0.165f;
        private const float MinScale = 0.675f;
        private const float MaxScale = 2.7f;
        private const float PopDuration = 0.25f;

        private static readonly Color Wood = new Color(0.55f, 0.36f, 0.2f);
        private static readonly Color Water = new Color(0.13f, 0.3f, 0.55f);
        private static readonly Color Zone = new Color(0.45f, 0.9f, 0.35f);
        private static readonly Color ZoneStunned = new Color(0.5f, 0.6f, 0.5f);
        private static readonly Color FishColor = new Color(1f, 0.55f, 0.15f);
        private static readonly Color MeterLow = new Color(0.95f, 0.3f, 0.2f);
        private static readonly Color MeterMid = new Color(1f, 0.8f, 0.2f);
        private static readonly Color MeterHigh = new Color(0.4f, 0.9f, 0.3f);

        private Transform _content;
        private Transform _zone;
        private Transform _fish;
        private Transform _fishTail;
        private Transform _fill;
        private MeshRenderer _zoneRenderer;
        private MeshRenderer _fillRenderer;
        private Material _zoneIdle, _zoneActive, _zoneStunned, _meterLow, _meterMid, _meterHigh;
        private Transform _fishShape;
        private Transform _outline;
        private MeshRenderer[] _fishBody;
        private MeshRenderer _eye;
        private MeshRenderer[] _fishRenderers;
        private MeshRenderer[] _outlineRenderers;
        private Material _fishNormal, _outlineDark, _water;
        private Mesh _starMesh;
        private MeshRenderer[] _frameRenderers;
        private CatchBarParts _parts;
        private readonly Dictionary<FishTrait, TraitView> _views = new Dictionary<FishTrait, TraitView>();
        private TraitView _view;

        // Fight timer under the bar; part of _content, so it turns with Spinny and shakes with Chonky
        private TMPro.TextMeshPro _timer;

        private Transform _anchor;
        private float _sizeMultiplier = 1f;
        private float _time;
        private bool _hiding;

        public static CatchBarView Create(Transform parent)
        {
            var go = new GameObject("CatchBar");
            go.transform.SetParent(parent, false);
            go.AddComponent<World.Billboard>();   // ours: before 1.47 the game has a Billboard too, and it would win
            var view = go.AddComponent<CatchBarView>();
            view.Build();
            go.SetActive(false);
            return view;
        }

        private void Build()
        {
            _content = new GameObject("Content").transform;
            _content.SetParent(transform, false);

            _zoneIdle = MaterialFactory.Opaque(Zone);
            _zoneActive = MaterialFactory.Glowing(Zone, 0.25f);
            _zoneStunned = MaterialFactory.Opaque(ZoneStunned);
            // Flat (no baked shading), so a Chameleon fish wearing it matches the track exactly
            _water = MaterialFactory.Glowing(Water, 0f);
            _meterLow = MaterialFactory.Opaque(MeterLow);
            _meterMid = MaterialFactory.Opaque(MeterMid);
            _meterHigh = MaterialFactory.Opaque(MeterHigh);

            // Track
            var frame = MeshUtil.Part(PrimitiveType.Cube, _content, new Vector3(0f, 0f, 0.02f), Vector3.zero, new Vector3(TrackWidth + 0.08f, TrackHeight + 0.08f, 0.03f), Wood, "Frame");
            MeshUtil.Part(PrimitiveType.Cube, _content, Vector3.zero, Vector3.zero, new Vector3(TrackWidth, TrackHeight, 0.02f), Water, "Track")
                .GetComponent<MeshRenderer>().sharedMaterial = _water;

            _zone = MeshUtil.Part(PrimitiveType.Cube, _content, new Vector3(0f, 0f, -0.015f), Vector3.zero,
                new Vector3(TrackWidth * 0.9f, TrackHeight * 0.3f, 0.015f), Zone, "Zone").transform;
            _zoneRenderer = _zone.GetComponent<MeshRenderer>();

            // Fish icon: body + tail, white vertices so the material sets the color (orange unless a trait says otherwise)
            _fish = new GameObject("Fish").transform;
            _fish.SetParent(_content, false);
            _fish.localPosition = new Vector3(0f, 0f, -0.035f);
            _fishShape = new GameObject("Shape").transform;
            _fishShape.SetParent(_fish, false);
            var body = MeshUtil.Part(PrimitiveType.Sphere, _fishShape, Vector3.zero, Vector3.zero, new Vector3(0.11f, 0.065f, 0.03f), Color.white, "Body");
            _eye = MeshUtil.Part(PrimitiveType.Sphere, _fishShape, new Vector3(0.028f, 0.01f, -0.012f), Vector3.zero, Vector3.one * 0.016f, Color.black, "Eye").GetComponent<MeshRenderer>();
            _fishTail = MeshUtil.Part(PrimitiveType.Cube, _fishShape, new Vector3(-0.065f, 0f, 0f), new Vector3(0f, 0f, 45f), new Vector3(0.04f, 0.04f, 0.02f), Color.white, "Tail").transform;
            _fishBody = new[] { body.GetComponent<MeshRenderer>(), _fishTail.GetComponent<MeshRenderer>() };
            // An outline around the fish, off unless a trait uses it (Golden's dark one, Chameleon's see-through shimmer)
            _outlineDark = MaterialFactory.Opaque(new Color(0.12f, 0.06f, 0.02f));
            _outline = new GameObject("Outline").transform;
            _outline.SetParent(_fishShape, false);
            _outlineRenderers = new[]
            {
                MeshUtil.Part(PrimitiveType.Sphere, _outline, new Vector3(0f, 0f, 0.008f), Vector3.zero, new Vector3(0.128f, 0.083f, 0.02f), Color.white, "Body").GetComponent<MeshRenderer>(),
                MeshUtil.Part(PrimitiveType.Cube, _outline, new Vector3(-0.065f, 0f, 0.008f), new Vector3(0f, 0f, 45f), new Vector3(0.055f, 0.055f, 0.015f), Color.white, "Tail").GetComponent<MeshRenderer>(),
            };
            _fishRenderers = _fish.GetComponentsInChildren<MeshRenderer>(true);
            _fishNormal = MaterialFactory.Opaque(FishColor);

            // Little stars for trait looks
            _starMesh = MeshUtil.Star();
            var stars = new MeshRenderer[CatchBarParts.StarCount];
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i] = MeshUtil.MeshObject("Star", _content, _starMesh, MaterialFactory.Transparent()).GetComponent<MeshRenderer>();
                stars[i].transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // the star lies in XZ; stand it up to face the player
                stars[i].enabled = false;
            }

            // Progress meter, beside the track
            float meterX = TrackWidth / 2f + MeterGap;
            var meterFrame = MeshUtil.Part(PrimitiveType.Cube, _content, new Vector3(meterX, 0f, 0.02f), Vector3.zero, new Vector3(MeterWidth + 0.04f, TrackHeight + 0.08f, 0.03f), Wood, "MeterFrame");
            _frameRenderers = new[] { frame.GetComponent<MeshRenderer>(), meterFrame.GetComponent<MeshRenderer>() };
            MeshUtil.Part(PrimitiveType.Cube, _content, new Vector3(meterX, 0f, 0f), Vector3.zero, new Vector3(MeterWidth, TrackHeight, 0.02f), new Color(0.15f, 0.12f, 0.1f), "MeterBack");
            _fill = MeshUtil.Part(PrimitiveType.Cube, _content, new Vector3(meterX, 0f, -0.012f), Vector3.zero, new Vector3(MeterWidth, TrackHeight, 0.015f), MeterMid, "MeterFill").transform;
            _fillRenderer = _fill.GetComponent<MeshRenderer>();

            _parts = new CatchBarParts
            {
                Block = new MaterialPropertyBlock(),
                ZoneColor = Zone,
                FrameColor = Wood,
                ZoneRenderer = _zoneRenderer,
                FrameRenderers = _frameRenderers,
                Content = _content,
                Fish = _fish,
                FishShape = _fishShape,
                FishBody = _fishBody,
                FishRenderers = _fishRenderers,
                Eye = _eye,
                Outline = _outline,
                OutlineRenderers = _outlineRenderers,
                FishNormal = _fishNormal,
                WaterMaterial = _water,
                TrackWidth = TrackWidth,
                TrackHeight = TrackHeight,
                Bottom = -TrackHeight / 2f,
            };
            _parts.SetStars(stars);

            foreach (FishTrait trait in FishTraits.All)
            {
                var view = TraitViews.Create(trait);
                view.Build(_parts);
                _views[trait] = view;
            }
        }

        /// <summary>
        /// Shows the bar next to <paramref name="anchor"/> (the bobber), scaled by the size setting and dressed for the
        /// fish's trait. The saber colors are for a Dancer's notes.
        /// </summary>
        public void Show(Transform anchor, float sizeMultiplier, FishTrait trait, Color leftSaber, Color rightSaber)
        {
            _anchor = anchor;
            _sizeMultiplier = Mathf.Max(0.1f, sizeMultiplier);
            _time = 0f;
            _hiding = false;
            _parts.Shake = 0f;
            _parts.LeftSaber = leftSaber;
            _parts.RightSaber = rightSaber;

            // The plain fish, then this fish's trait on top
            foreach (var r in _fishBody) r.sharedMaterial = _fishNormal;
            _eye.sharedMaterial = MaterialFactory.Opaque(Color.black);
            _outline.gameObject.SetActive(false);
            foreach (var r in _outlineRenderers)
            {
                r.sharedMaterial = _outlineDark;
                r.SetPropertyBlock(null);
            }
            foreach (var r in _fishRenderers) r.enabled = true;
            _fishShape.localScale = Vector3.one;
            _parts.HideStars();
            _content.localRotation = Quaternion.identity;
            _content.localPosition = Vector3.zero;
            foreach (var view in _views.Values) view.Reset(_parts);
            _view = _views[trait];
            _view.Dress(_parts);
            gameObject.SetActive(true);
        }

        /// <summary>Shows how long the fight has run ("23.4s") under the bar, or hides the timer with null.</summary>
        public void SetTimer(float? seconds)
        {
            if (seconds == null)
            {
                if (_timer != null) _timer.gameObject.SetActive(false);
                return;
            }
            if (_timer == null)
            {
                _timer = FloatingText.CreateText(_content, "", Color.white, 1.6f);
                if (_timer == null) return;
                // Centered under the track and the meter, just below the frame
                _timer.transform.localPosition = new Vector3((TrackWidth / 2f + MeterGap) / 2f, -TrackHeight / 2f - 0.13f, -0.02f);
            }
            _timer.gameObject.SetActive(true);
            _timer.text = Loc.Get("BF_FMT_SECONDS", ("s", seconds.Value.ToString("0.0", Loc.Culture)));
        }

        public void Hide()
        {
            if (!gameObject.activeSelf || _hiding) return;
            _hiding = true;
            _time = 0f;
        }

        /// <summary>Sounds, jolts and splashes from the fish's trait for what the fight did this tick.</summary>
        public void React(TraitReactions reactions, CatchMinigame game) => _views[game.Trait].React(reactions, game);

        /// <summary>The fight perks' tells (see Perks/Views): everything goes back to normal, then each perk's view paints on top.</summary>
        private void RenderPerks(CatchMinigame game, float stun)
        {
            _zoneRenderer.SetPropertyBlock(null);
            foreach (var r in _frameRenderers) r.SetPropertyBlock(null);
            _parts.ZoneStunned = stun > 0f;
            _parts.Tremble = 0f;
            foreach (var perk in game.Perks)
                BarPerkViews.For(perk)?.Render(_parts, game.PerkLevel(perk));
        }

        public void Render(CatchMinigame game)
        {
            float bottom = -TrackHeight / 2f;
            float zoneHeight = TrackHeight * game.ZoneSize;
            _zone.localScale = new Vector3(_zone.localScale.x, zoneHeight, _zone.localScale.z);
            // A stunned zone grays out and jitters while it can't move
            float stun = game.ZoneStunned;
            float zoneY = bottom + game.ZonePosition * TrackHeight + zoneHeight / 2f;
            _zone.localPosition = new Vector3(stun > 0f ? Random.Range(-0.012f, 0.012f) * stun : 0f, zoneY, -0.015f);
            _zoneRenderer.sharedMaterial = stun > 0f ? _zoneStunned : game.FishInZone ? _zoneActive : _zoneIdle;
            RenderPerks(game, stun);

            float fishY = bottom + Mathf.Clamp(game.FishPosition * TrackHeight, 0.04f, TrackHeight - 0.04f);
            _fish.localPosition = new Vector3(0f, fishY, -0.035f);

            _parts.FishY = fishY;
            _parts.ZoneY = zoneY;
            _parts.Stun = stun;
            _parts.Twirl = 0f;
            _view.Render(_parts, game);

            _fish.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(Time.time * 9f) * (6f + 18f * game.FishAgitation) + _parts.Twirl);
            _fishTail.localEulerAngles = new Vector3(0f, Mathf.Sin(Time.time * 22f) * 35f, 45f);

            // A view can shake the bar (Chonky's slam) or make it tremble (a strained Glass Rod line, harder as it nears snapping)
            if (_parts.Shake > 0f || _parts.Tremble > 0f)
            {
                _parts.Shake -= Time.deltaTime;
                float amount = Mathf.Max(0.035f * Mathf.Max(0f, _parts.Shake) / CatchBarParts.ShakeTime, _parts.Tremble);
                _content.localPosition = new Vector3(Random.Range(-amount, amount), Random.Range(-amount, amount), 0f);
            }
            else
            {
                _content.localPosition = Vector3.zero;
            }

            float p = Mathf.Clamp01(game.Progress);
            var fillScale = _fill.localScale;
            fillScale.y = Mathf.Max(0.001f, TrackHeight * p);
            _fill.localScale = fillScale;
            _fill.localPosition = new Vector3(_fill.localPosition.x, bottom + fillScale.y / 2f, _fill.localPosition.z);
            _fillRenderer.sharedMaterial = p < 0.3f ? _meterLow : p < 0.7f ? _meterMid : _meterHigh;
        }

        private void LateUpdate()
        {
            _time += Time.deltaTime;
            var cam = Camera.main;
            if (_anchor == null || cam == null) return;

            // Constant apparent size: scale with distance from the player's head
            Vector3 head = cam.transform.position;
            float distance = Vector3.Distance(head, _anchor.position);
            float scale = Mathf.Clamp(distance * AngularSize, MinScale, MaxScale) * _sizeMultiplier;

            // Beside the bobber (to the player's right) and lifted above the water
            Vector3 toBobber = _anchor.position - head;
            toBobber.y = 0f;
            Vector3 right = Vector3.Cross(Vector3.up, toBobber.normalized);
            transform.position = _anchor.position + right * (0.45f * scale) + Vector3.up * (0.8f * scale + 0.1f);

            float pop;
            if (_hiding)
            {
                pop = 1f - Mathf.Clamp01(_time / 0.2f);
                if (pop <= 0f)
                {
                    gameObject.SetActive(false);
                    return;
                }
            }
            else
            {
                float t = Mathf.Clamp01(_time / PopDuration);
                pop = 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);
            }

            transform.localScale = Vector3.one * (scale * pop);
            _view.LateRender(_parts, _time);
        }

        private void OnDestroy()
        {
            if (_starMesh != null) Destroy(_starMesh);
        }
    }
}
