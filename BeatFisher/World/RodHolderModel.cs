using System.Collections.Generic;
using BeatFisher.Fish;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// The rod container beside the rod stand: a cartoon model that opens and closes (with a little bounce) and
    /// holds a display copy of each unlocked rod, the picked one lifted up in its slot. It holds at most
    /// <see cref="SlotCount"/> rods; with more unlocked, it shows a window that slides to keep the picked rod in view.
    /// The look (barrel, crate, bucket: the rod container skins) comes from the subclass.
    /// </summary>
    internal abstract class RodHolderModel : MonoBehaviour
    {
        // Over the void just right of the dock, beside the rod stand and close to the player, clear of the menu screens
        public static readonly Vector3 Position = new Vector3(1.1f, 0f, 0.2f);
        public const int SlotCount = 6;

        private const float OpenSpeed = 6f;
        private const float LiftHeight = 0.12f;
        private const float LiftDuration = 0.35f;

        private class Slot
        {
            public Transform Rod;
            public float From, To, Time = 1f, Wiggle;
            public float Lift => Mathf.LerpUnclamped(From, To, EaseOutBack(Mathf.Clamp01(Time / LiftDuration)));
        }

        private readonly Dictionary<RodType, Slot> _slots = new Dictionary<RodType, Slot>();
        private readonly List<RodType> _shown = new List<RodType>();
        private int _windowStart;
        private float _open;
        private float _openTarget;
        private float _wobble;

        /// <summary>Parent of the display rods.</summary>
        protected Transform RodRoot { get; private set; }

        /// <summary>Where the picker panel sits, in the model's local space.</summary>
        public abstract Vector3 PanelOffset(bool open);
        /// <summary>The invisible click target in front of the model (canvas units of 0.01 m) and its local center.</summary>
        public abstract Vector2 HitSize { get; }
        public abstract Vector3 HitOffset { get; }

        protected abstract void BuildBody();
        /// <summary>Poses the moving parts (doors, lid) for an openness of 0 (closed) to 1 (open).</summary>
        protected abstract void ApplyOpen(float open);
        /// <summary>Where a rod's butt stands (local), and its lean, for slot <paramref name="index"/> of <paramref name="count"/>.</summary>
        protected abstract void SlotPose(int index, int count, float open, out Vector3 position, out Quaternion rotation);

        /// <summary>Builds the container for a rod container skin id (Fish/Cosmetic.cs); unknown ids build the barrel.</summary>
        public static RodHolderModel Create(string skin, Transform parent, bool open) => skin switch
        {
            Skin.Crate => Create<RodCrateModel>(parent, open),
            Skin.Bucket => Create<RodBucketModel>(parent, open),
            Skin.Barrel => Create<RodBarrelModel>(parent, open),
            _ => Unknown(skin, parent, open),
        };

        private static RodHolderModel Unknown(string skin, Transform parent, bool open)
        {
            Plugin.Log.Error($"No rod container model for the skin \"{skin}\".");
            return Create<RodBarrelModel>(parent, open);
        }

        public static RodHolderModel Create<T>(Transform parent, bool open) where T : RodHolderModel
        {
            var go = new GameObject("RodHolder");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Position;
            // Front (-Z) faces the player, who stands at the origin
            go.transform.localEulerAngles = new Vector3(0f, Mathf.Atan2(Position.x, Position.z) * Mathf.Rad2Deg, 0f);
            var model = go.AddComponent<T>();
            model.RodRoot = new GameObject("Rods").transform;
            model.RodRoot.SetParent(go.transform, false);
            model.BuildBody();
            model._open = model._openTarget = open ? 1f : 0f;
            model.Apply();
            return model;
        }

        public void SetOpen(bool open)
        {
            _openTarget = open ? 1f : 0f;
            _wobble = 1f;
        }

        /// <summary>Shows these rods (the unlocked ones, in order), lifting <paramref name="lifted"/> (null lifts none).</summary>
        public void SetRods(IReadOnlyList<RodType> rods, RodType lifted)
        {
            // Slide the window just enough to keep the lifted rod in it
            int index = -1;
            for (int i = 0; i < rods.Count; i++)
                if (rods[i] == lifted) index = i;
            if (index >= 0)
            {
                if (index < _windowStart) _windowStart = index;
                if (index >= _windowStart + SlotCount) _windowStart = index - SlotCount + 1;
            }
            _windowStart = Mathf.Clamp(_windowStart, 0, Mathf.Max(0, rods.Count - SlotCount));

            _shown.Clear();
            for (int i = _windowStart; i < rods.Count && _shown.Count < SlotCount; i++)
                _shown.Add(rods[i]);

            foreach (var pair in _slots)
                pair.Value.Rod.gameObject.SetActive(_shown.Contains(pair.Key));
            foreach (var rod in _shown)
            {
                if (!_slots.TryGetValue(rod, out var slot))
                {
                    slot = new Slot { Rod = RodDisplay.Build(RodRoot, rod) };
                    _slots[rod] = slot;
                }
                slot.Rod.gameObject.SetActive(true);
                float to = rod == lifted ? LiftHeight : 0f;
                if (!Mathf.Approximately(slot.To, to))
                {
                    slot.From = slot.Lift;
                    slot.To = to;
                    slot.Time = 0f;
                    if (to > 0f) slot.Wiggle = 1f;
                }
            }
            Apply();
        }

        private void Update()
        {
            if (!Mathf.Approximately(_open, _openTarget))
            {
                _open = Mathf.Lerp(_open, _openTarget, 1f - Mathf.Exp(-OpenSpeed * Time.deltaTime * 2f));
                if (Mathf.Abs(_open - _openTarget) < 0.002f) _open = _openTarget;
            }
            _wobble = Mathf.Max(0f, _wobble - Time.deltaTime * 2.5f);
            foreach (var rod in _shown)
            {
                var slot = _slots[rod];
                slot.Time += Time.deltaTime;
                slot.Wiggle = Mathf.Max(0f, slot.Wiggle - Time.deltaTime * 2f);
            }
            Apply();
        }

        private void Apply()
        {
            // A little cartoon bounce of the whole container as it opens or closes
            float bounce = Mathf.Sin(_wobble * Mathf.PI * 3f) * _wobble;
            transform.localScale = new Vector3(1f + 0.03f * bounce, 1f - 0.04f * bounce, 1f + 0.03f * bounce);
            ApplyOpen(_open);

            for (int i = 0; i < _shown.Count; i++)
            {
                var slot = _slots[_shown[i]];
                SlotPose(i, _shown.Count, _open, out var pos, out var rot);
                // Only an open container shows off the picked rod
                float lift = slot.Lift * _open;
                float wiggle = Mathf.Sin(slot.Wiggle * Mathf.PI * 4f) * slot.Wiggle * 6f;
                slot.Rod.localPosition = pos + rot * Vector3.up * lift;
                slot.Rod.localRotation = rot * Quaternion.Euler(0f, 0f, wiggle);
            }
        }

        private static float EaseOutBack(float t)
        {
            const float c = 1.7f;
            float u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }

        /// <summary>A hinged part: a pivot at <paramref name="hinge"/> to rotate, the caller hangs the panel off it.</summary>
        protected Transform Pivot(string name, Vector3 hinge)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = hinge;
            return pivot;
        }
    }
}
