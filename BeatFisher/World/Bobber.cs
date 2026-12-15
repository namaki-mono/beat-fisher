using System;
using BeatFisher.Content;
using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// The bobber. Hangs under the rod tip, flies ballistically when cast, floats on the water, and skims back when reeled in.
    /// </summary>
    internal class Bobber : MonoBehaviour
    {
        public enum Mode { Hanging, Flying, Floating, Grounded, Reeling }

        private const float HangLength = 0.3f;
        private const float HangStiffness = 60f;
        private const float HangDamping = 8f;
        private const float TightHangStiffness = 180f;
        private const float TightHangDamping = 14f;
        private const float ReelSpeed = 7f;
        private const float BobAmplitude = 0.012f;
        private const float BobFrequency = 1.6f;

        private static readonly Color Red = new Color(0.95f, 0.2f, 0.2f);

        public Mode State { get; private set; } = Mode.Hanging;

        /// <summary>Hangs on a stiffer spring, keeping closer to the rod tip through a swing.</summary>
        public bool TightHang { get; set; }

        /// <summary>Raised when a cast lands. The argument is true if it landed on the water.</summary>
        public event Action<bool> Landed;
        /// <summary>Raised when a reel-in reaches the rod tip.</summary>
        public event Action ReeledIn;

        private Transform _tip;
        private Vector3 _velocity;
        private Vector3 _launchPos;
        private float _launchTime;
        private Vector3 _restPos;
        private float _bobPhase;
        private float _extraDip;

        private MeshRenderer _top, _bottom;

        public static Bobber Create(Transform parent)
        {
            var go = new GameObject("Bobber");
            go.transform.SetParent(parent, false);
            var bobber = go.AddComponent<Bobber>();
            (bobber._top, bobber._bottom) = BuildModel(go.transform);
            return bobber;
        }

        /// <summary>The bobber's shape (top, bottom, stem) under <paramref name="parent"/>, also used by the Customize preview.</summary>
        public static (MeshRenderer top, MeshRenderer bottom) BuildModel(Transform parent)
        {
            var top = MeshUtil.Part(PrimitiveType.Sphere, parent, new Vector3(0f, 0.012f, 0f), Vector3.zero, new Vector3(0.07f, 0.05f, 0.07f), Red, "Top");
            var bottom = MeshUtil.Part(PrimitiveType.Sphere, parent, new Vector3(0f, -0.012f, 0f), Vector3.zero, new Vector3(0.068f, 0.05f, 0.068f), Color.white, "Bottom");
            MeshUtil.Part(PrimitiveType.Cylinder, parent, new Vector3(0f, 0.05f, 0f), Vector3.zero, new Vector3(0.008f, 0.02f, 0.008f), Color.white, "Stem");
            return (top.GetComponent<MeshRenderer>(), bottom.GetComponent<MeshRenderer>());
        }

        /// <summary>Paints the bobber (its cosmetic).</summary>
        public void SetColors(Color top, Color bottom)
        {
            _top.sharedMaterial = MaterialFactory.Opaque(top);
            _bottom.sharedMaterial = MaterialFactory.Opaque(bottom);
        }

        /// <summary>Where the fishing line attaches.</summary>
        public Vector3 LineAttach => transform.position + Vector3.up * 0.07f;

        public void Hang(Transform tip)
        {
            _tip = tip;
            if (State != Mode.Hanging)
            {
                transform.position = tip.position + Vector3.down * HangLength;
                _velocity = Vector3.zero;
            }
            State = Mode.Hanging;
        }

        private MeshRenderer _bait;

        /// <summary>Shows the current bait dangling on the hook under the bobber, in the bait's color.</summary>
        public void SetBait(Color color)
        {
            if (_bait == null)
            {
                // A short line to a little wiggly worm/lure
                MeshUtil.Part(PrimitiveType.Cylinder, transform, new Vector3(0f, -0.06f, 0f), Vector3.zero, new Vector3(0.003f, 0.03f, 0.003f), Color.white, "Leader");
                _bait = MeshUtil.Part(PrimitiveType.Capsule, transform, new Vector3(0f, -0.1f, 0f), new Vector3(0f, 0f, 25f), new Vector3(0.025f, 0.022f, 0.025f), color, "Bait")
                    .GetComponent<MeshRenderer>();
            }
            _bait.sharedMaterial = MaterialFactory.Opaque(color);
        }

        /// <summary>Where a hooked fish has dragged the bobber, relative to where it landed.</summary>
        public Vector3 FightOffset { get; set; }

        /// <summary>Where the bobber landed (before any fight drag).</summary>
        public Vector3 RestPosition => _restPos;

        public void Launch(Vector3 velocity)
        {
            _velocity = velocity;
            _launchPos = transform.position;
            _launchTime = Time.time;
            State = Mode.Flying;
            FightOffset = Vector3.zero;
        }

        public void ReelIn()
        {
            State = Mode.Reeling;
        }

        /// <summary>Pushes the bobber under briefly (nibbles/bites).</summary>
        public void Dip(float depth) => _extraDip = Mathf.Max(_extraDip, depth);

        private void Update()
        {
            float dt = Time.deltaTime;
            switch (State)
            {
                case Mode.Hanging:
                    if (_tip == null) return;
                    // Damped spring toward the hang point gives a cartoony wobble when the rod moves
                    var target = _tip.position + Vector3.down * HangLength;
                    var accel = (target - transform.position) * (TightHang ? TightHangStiffness : HangStiffness) -
                                _velocity * (TightHang ? TightHangDamping : HangDamping);
                    _velocity += accel * dt;
                    transform.position += _velocity * dt;
                    break;

                case Mode.Flying:
                    var flight = Tuning.Current.Casting;
                    _velocity += Vector3.down * flight.Gravity * dt;
                    _velocity *= Mathf.Exp(-flight.AirDrag * dt);
                    var next = transform.position + _velocity * dt;
                    if (next.y <= Lake.SurfaceY && _velocity.y < 0f)
                    {
                        bool onWater = Lake.Contains(next);
                        next.y = onWater ? Lake.SurfaceY : 0.03f;
                        transform.position = next;
                        _restPos = next;
                        _bobPhase = 0f;
                        State = onWater ? Mode.Floating : Mode.Grounded;
                        Plugin.Log.Info($"Cast landed {(onWater ? "on the water" : "off the water")}: {Vector3.Distance(new Vector3(next.x, 0f, next.z), new Vector3(_launchPos.x, 0f, _launchPos.z)):F1} m in {Time.time - _launchTime:F2} s.");
                        Landed?.Invoke(onWater);
                        return;
                    }
                    transform.position = next;
                    break;

                case Mode.Floating:
                    _bobPhase += dt * BobFrequency * Mathf.PI * 2f;
                    _extraDip = Mathf.MoveTowards(_extraDip, 0f, dt * 0.12f);
                    transform.position = _restPos + FightOffset + Vector3.up * (Mathf.Sin(_bobPhase) * BobAmplitude - _extraDip);
                    break;

                case Mode.Reeling:
                    if (_tip == null) return;
                    var hangPoint = _tip.position + Vector3.down * HangLength;
                    var pos = transform.position;
                    // Skim along the water until close, then lift up to the tip
                    var flatTarget = new Vector3(hangPoint.x, pos.y, hangPoint.z);
                    pos = Vector3.MoveTowards(pos, flatTarget, ReelSpeed * dt);
                    float flatDist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(hangPoint.x, hangPoint.z));
                    if (flatDist < 1.5f)
                        pos.y = Mathf.MoveTowards(pos.y, hangPoint.y, ReelSpeed * dt);
                    transform.position = pos;
                    if (Vector3.Distance(pos, hangPoint) < 0.05f)
                    {
                        _velocity = Vector3.zero;
                        State = Mode.Hanging;
                        ReeledIn?.Invoke();
                    }
                    break;
            }
        }
    }
}
