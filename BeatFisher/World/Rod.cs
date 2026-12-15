using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// The fishing rod (placeholder primitives) and the stand it rests on.
    /// Rod local space: +Z runs from the handle to the tip, and the grip sits at the origin.
    /// </summary>
    internal class Rod : MonoBehaviour
    {
        // Within arm's reach to the player's front-right
        public static readonly Vector3 StandPosition = new Vector3(0.5f, 0.045f, 0.4f);   // on the dock
        /// <summary>The default height of the resting grip above the floor (the Rod Stand Height setting changes it).</summary>
        public const float DefaultGripHeight = 1f;
        private static readonly Quaternion RestRotation = Quaternion.Euler(-55f, 10f, 0f);

        // The resting grip's height above the stand's base (the cradle sits just under it, the post just under that)
        private float _gripHeight = DefaultGripHeight;
        private Vector3 _standPos = StandPosition;
        private float _restHeight = DefaultGripHeight - StandPosition.y;
        private Vector3 RestPosition => _standPos + new Vector3(0f, _restHeight, 0f);

        /// <summary>Where the grip rests on the stand: the hand has to be near here to pick the rod up or put it back.</summary>
        public Vector3 StandGripPosition => RestPosition;

        public const float Length = 1.65f;
        private const float ReturnDuration = 0.45f;
        private const float ReturnHopHeight = 0.25f;

        private static readonly Color Wood = new Color(0.55f, 0.36f, 0.2f);

        // The blank is a chain of jointed segments so it can bend under load, tip end most, like a real rod
        private const int BlankJoints = 10;
        private const float BlankStart = 0.15f;      // where the handle ends
        private const float BlankThickness = 0.012f;
        private const float TipTaper = 0.55f;        // the last segment's thickness, relative to the first
        private const float MaxBendDegrees = 50f;
        private static readonly int[] GuideJoints = { 1, 3, 5, 7, 9 };
        private const float LineWidth = 0.004f;      // like the fishing line
        private const int LinePointsPerSpan = 8;
        private const float RodLineSlack = 0.06f;    // the droop between guides while the rod isn't loaded
        private const float BendStiffness = 70f;     // an under-damped spring: eases in, twangs back with a wobble
        private const float BendDamping = 7f;
        private const float JoltSpeed = 8f;

        /// <summary>The (bendable) tip: the line and the hanging bobber follow it.</summary>
        public Transform Tip { get; private set; }
        /// <summary>Where the tip would be on a straight rod: casts and hook flicks are measured here, so a bend never fakes a flick.</summary>
        public Transform AimTip { get; private set; }
        public Transform Grip => transform;
        public bool OnStand { get; private set; } = true;

        private Transform _stand;
        private Transform _post;
        private Transform _cradle;
        private Transform[] _joints;
        private MeshRenderer[] _blankSegments;
        private float[] _bendShare;
        private float _bend;
        private float _bendVelocity;
        private float _pullTension;
        private Vector3 _pullToward;
        private int _pullFrame = -1;
        private Vector3 _bendAxis = Vector3.right;   // pitching the tip down
        private float _bendLimit = MaxBendDegrees;
        private bool _straight = true;
        private Transform[] _guides;
        private Transform[] _linePoints;
        private LineRenderer _rodLine;
        private MeshRenderer _handle;
        private MeshRenderer _reel;
        private MeshRenderer _tipBead;
        private Color _blankColor = new Color(0.25f, 0.45f, 0.85f);
        private float _returnTime = -1f;
        private Vector3 _returnFromPos;
        private Quaternion _returnFromRot;

        public static Rod Create(Transform parent)
        {
            var stand = new GameObject("RodStand").transform;
            stand.SetParent(parent, false);
            stand.localPosition = StandPosition;
            var post = MeshUtil.Part(PrimitiveType.Cylinder, stand, Vector3.zero, Vector3.zero, Vector3.one, Wood, "Post").transform;
            MeshUtil.Part(PrimitiveType.Cylinder, stand, new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.3f, 0.02f, 0.3f), Wood, "Base");
            var cradle = MeshUtil.Part(PrimitiveType.Cube, stand, Vector3.zero, new Vector3(0f, 10f, 0f), new Vector3(0.14f, 0.03f, 0.05f), Wood, "Cradle").transform;

            var go = new GameObject("Rod");
            go.transform.SetParent(parent, false);
            var rod = go.AddComponent<Rod>();
            rod._stand = stand;
            rod._post = post;
            rod._cradle = cradle;
            rod.Build();
            rod.ShapeStand();
            rod.SnapToStand();
            return rod;
        }

        /// <summary>Raises or lowers the stand so the resting grip sits <paramref name="gripHeight"/> m above the floor.</summary>
        public void SetStandHeight(float gripHeight)
        {
            _gripHeight = gripHeight;
            float rest = Mathf.Max(0.3f, gripHeight - _standPos.y);
            if (Mathf.Approximately(rest, _restHeight)) return;
            _restHeight = rest;
            ShapeStand();
            // A resting rod moves with it; one on its way back lands at the new height
            if (OnStand && _returnTime < 0f) SnapToStand();
        }

        /// <summary>Stands the rod on the dock, or on the menu floor (the Mini pond has no dock). The grip keeps its height.</summary>
        public void SetOnDock(bool onDock)
        {
            var pos = onDock ? StandPosition : new Vector3(StandPosition.x, 0f, StandPosition.z);
            if (pos == _standPos) return;
            _standPos = pos;
            _stand.localPosition = pos;
            _restHeight = Mathf.Max(0.3f, _gripHeight - pos.y);
            ShapeStand();
            // A resting rod moves with it; one on its way back lands at the new height
            if (OnStand && _returnTime < 0f) SnapToStand();
        }

        private void ShapeStand()
        {
            float postTop = _restHeight - 0.05f;
            _post.localPosition = new Vector3(0f, postTop / 2f, 0f);
            _post.localScale = new Vector3(0.05f, postTop / 2f, 0.05f);
            _cradle.localPosition = new Vector3(0f, _restHeight - 0.03f, 0f);
        }

        private void Build()
        {
            // White meshes, tinted by their materials: the rod type's colors
            _handle = MeshUtil.Part(PrimitiveType.Cylinder, transform, new Vector3(0f, 0f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.035f, 0.15f, 0.035f), Color.white, "Handle").GetComponent<MeshRenderer>();
            _reel = MeshUtil.Part(PrimitiveType.Sphere, transform, new Vector3(0f, -0.045f, 0.06f), Vector3.zero, new Vector3(0.07f, 0.07f, 0.05f), Color.white, "Reel").GetComponent<MeshRenderer>();
            // The blank: each joint sits at the end of the one before, holding one tapering segment
            float segment = (Length - BlankStart) / BlankJoints;
            _joints = new Transform[BlankJoints];
            _blankSegments = new MeshRenderer[BlankJoints];
            _bendShare = new float[BlankJoints];
            float shareTotal = 0f;
            Transform parent = transform;
            for (int i = 0; i < BlankJoints; i++)
            {
                var joint = new GameObject("BlankJoint").transform;
                joint.SetParent(parent, false);
                joint.localPosition = new Vector3(0f, 0f, i == 0 ? BlankStart : segment);
                _joints[i] = joint;
                // A touch longer than the gap so the joints don't show seams when bent
                _blankSegments[i] = MeshUtil.Part(PrimitiveType.Cylinder, joint, new Vector3(0f, 0f, segment / 2f), new Vector3(90f, 0f, 0f),
                    new Vector3(BlankThickness, segment / 2f * 1.08f, BlankThickness), Color.white, "Blank").GetComponent<MeshRenderer>();
                _bendShare[i] = Mathf.Pow(i + 1, 1.6f);
                shareTotal += _bendShare[i];
                parent = joint;
            }
            for (int i = 0; i < BlankJoints; i++) _bendShare[i] /= shareTotal;

            // Line guides hanging under the blank (on the reel's side), riding the bend, smaller toward the tip
            _guides = new Transform[GuideJoints.Length];
            var eyes = new Transform[GuideJoints.Length];
            for (int g = 0; g < GuideJoints.Length; g++)
            {
                int i = GuideJoints[g];
                var holder = new GameObject("Guide").transform;
                holder.SetParent(_joints[i], false);
                holder.localPosition = new Vector3(0f, 0f, segment / 2f);
                _guides[g] = holder;
                eyes[g] = RodGuides.Guide(holder, Vector3.zero, Vector3.down, Vector3.forward, Mathf.Lerp(0.016f, 0.009f, i / (BlankJoints - 1f)));
            }
            SetBlankThickness(1f);
            SetBlankColor(_blankColor);

            var end = _joints[BlankJoints - 1];
            _tipBead = MeshUtil.Part(PrimitiveType.Sphere, end, new Vector3(0f, 0f, segment), Vector3.zero, Vector3.one * 0.022f, Color.white, "TipBead")
                .GetComponent<MeshRenderer>();
            Tip = new GameObject("Tip").transform;
            Tip.SetParent(end, false);
            Tip.localPosition = new Vector3(0f, 0f, segment);

            AimTip = new GameObject("AimTip").transform;
            AimTip.SetParent(transform, false);
            AimTip.localPosition = new Vector3(0f, 0f, Length);

            // The line on the rod: off the top of the reel, through each guide, to the tip bead
            var reelOut = new GameObject("ReelLineOut").transform;
            reelOut.SetParent(transform, false);
            reelOut.localPosition = new Vector3(0f, -0.012f, 0.07f);
            _linePoints = new Transform[eyes.Length + 2];
            _linePoints[0] = reelOut;
            for (int g = 0; g < eyes.Length; g++) _linePoints[g + 1] = eyes[g];
            _linePoints[_linePoints.Length - 1] = Tip;
            var lineObject = new GameObject("RodLine");
            lineObject.transform.SetParent(transform, false);
            _rodLine = RodGuides.Line(lineObject, LineWidth, true);
            _rodLine.positionCount = (_linePoints.Length - 1) * LinePointsPerSpan + 1;
        }

        /// <summary>Draws the rod's line through its guides, drooping a little between them while the rod isn't loaded.</summary>
        private void UpdateRodLine()
        {
            // Taut from 40% of the full bend up; a gentle droop when slack
            float slack = RodLineSlack * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_bend / 0.4f)));
            int n = 0;
            for (int s = 0; s < _linePoints.Length - 1; s++)
            {
                Vector3 a = _linePoints[s].position, b = _linePoints[s + 1].position;
                Vector3 bow = Vector3.down * (Vector3.Distance(a, b) * slack);
                for (int k = 0; k < LinePointsPerSpan; k++)
                    _rodLine.SetPosition(n++, RodGuides.Span(a, b, bow, k / (float)LinePointsPerSpan));
            }
            _rodLine.SetPosition(n, _linePoints[_linePoints.Length - 1].position);
        }

        private void SetBlankThickness(float thickness)
        {
            for (int i = 0; i < BlankJoints; i++)
            {
                var t = _blankSegments[i].transform;
                float width = BlankThickness * thickness * Mathf.Lerp(1f, TipTaper, i / (BlankJoints - 1f));
                t.localScale = new Vector3(width, t.localScale.y, width);
            }
            // Thicker blanks get bigger guides, so the eyes still clear the blank
            foreach (var guide in _guides) guide.localScale = Vector3.one * thickness;
        }

        /// <summary>
        /// Loads the rod this frame: <paramref name="tension"/> (0..1) bends it toward <paramref name="towardWorld"/> (the bobber).
        /// Call it every frame the rod is under load; when the calls stop, it springs back straight.
        /// </summary>
        public void Pull(float tension, Vector3 towardWorld)
        {
            _pullTension = Mathf.Clamp01(tension);
            _pullToward = towardWorld;
            _pullFrame = Time.frameCount;
        }

        /// <summary>A sudden tug (a hook, a slam): kicks the bend, which then settles back.</summary>
        public void Jolt(float amount) => _bendVelocity += amount * JoltSpeed;

        private void LateUpdate()
        {
            bool pulled = _pullFrame == Time.frameCount;
            float dt = Time.deltaTime;
            float target = pulled ? _pullTension : 0f;
            _bendVelocity += ((target - _bend) * BendStiffness - _bendVelocity * BendDamping) * dt;
            _bend = Mathf.Clamp(_bend + _bendVelocity * dt, -0.3f, 1.2f);

            if (!pulled && Mathf.Abs(_bend) < 0.002f && Mathf.Abs(_bendVelocity) < 0.01f)
            {
                _bend = _bendVelocity = 0f;
                if (!_straight)
                {
                    foreach (var joint in _joints) joint.localRotation = Quaternion.identity;
                    _straight = true;
                }
                UpdateRodLine();
                return;
            }

            if (pulled)
            {
                // Curve toward the line: rotate about the axis across the rod, perpendicular to where the bobber is
                Vector3 toward = transform.InverseTransformDirection(_pullToward - transform.position);
                var across = new Vector2(toward.x, toward.y);
                if (across.sqrMagnitude > 1e-6f)
                {
                    across.Normalize();
                    _bendAxis = new Vector3(-across.y, across.x, 0f);
                }
                // Never past the line itself
                _bendLimit = Vector3.Angle(Vector3.forward, toward) * 0.9f;
            }

            float total = Mathf.Clamp(_bend * MaxBendDegrees, -_bendLimit * 0.3f, _bendLimit);
            for (int i = 0; i < BlankJoints; i++)
                _joints[i].localRotation = Quaternion.AngleAxis(total * _bendShare[i], _bendAxis);
            _straight = false;
            UpdateRodLine();
        }

        /// <summary>Puts the rod in a hand. It keeps its rod type's colors (a saber-color blank is a later cosmetic unlock).</summary>
        public void AttachTo(Transform hand)
        {
            _returnTime = -1f;
            OnStand = false;
            transform.SetParent(hand, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        private void SetBlankColor(Color color)
        {
            var material = MaterialFactory.Opaque(_blankOverride ?? color);
            foreach (var segment in _blankSegments) segment.sharedMaterial = material;
        }

        // The Rod Color cosmetic: the blank's color in place of the rod type's own (null: the rod's own)
        private Color? _blankOverride;

        /// <summary>Overrides the blank's color (the Rod Color cosmetic), or with null goes back to the rod type's own.</summary>
        public void SetBlankOverride(Color? color)
        {
            _blankOverride = color;
            SetBlankColor(_blankColor);
        }

        private const float TipGlow = 0.6f;

        /// <summary>The tip bead's cosmetic: a glow in this color, or with null plain white.</summary>
        public void SetTipGlow(Color? color) =>
            _tipBead.sharedMaterial = color is Color c ? MaterialFactory.Glowing(c, TipGlow) : MaterialFactory.Opaque(Color.white);

        /// <summary>Tints the line on the rod (the line cosmetic).</summary>
        public void SetLineColor(Color color) => RodGuides.Tint(_rodLine, color);

        /// <summary>Dresses the rod as a rod type: handle and reel colors, the blank's thickness and its color on the stand.</summary>
        public void SetLook(Color handle, Color reel, Color blank, float thickness)
        {
            _handle.sharedMaterial = MaterialFactory.Opaque(handle);
            _reel.sharedMaterial = MaterialFactory.Opaque(reel);
            _handle.transform.localScale = new Vector3(0.035f * Mathf.Sqrt(thickness), 0.15f, 0.035f * Mathf.Sqrt(thickness));
            SetBlankThickness(thickness);
            _blankColor = blank;
            SetBlankColor(blank);
        }

        /// <summary>Hops the rod back onto its stand.</summary>
        public void ReturnToStand()
        {
            transform.SetParent(_stand.parent, true);
            _returnFromPos = transform.position;
            _returnFromRot = transform.rotation;
            _returnTime = 0f;
        }

        /// <summary>Puts the rod back on its stand instantly (no hop), e.g. when the mod is switched off.</summary>
        public void ResetToStand()
        {
            transform.SetParent(_stand.parent, true);
            _returnTime = -1f;
            SnapToStand();
        }

        private void SnapToStand()
        {
            transform.position = RestPosition;
            transform.rotation = RestRotation;
            OnStand = true;
        }

        private void Update()
        {
            if (_returnTime < 0f) return;

            _returnTime += Time.deltaTime;
            float t = Mathf.Clamp01(_returnTime / ReturnDuration);
            float eased = 1f - (1f - t) * (1f - t);
            transform.position = Vector3.Lerp(_returnFromPos, RestPosition, eased) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * ReturnHopHeight);
            transform.rotation = Quaternion.Slerp(_returnFromRot, RestRotation, eased);
            if (t >= 1f)
            {
                _returnTime = -1f;
                SnapToStand();
            }
        }
    }
}
