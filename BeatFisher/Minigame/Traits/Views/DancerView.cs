using BeatFisher.Feedback;
using BeatFisher.Minigame.Perks.Views;
using BeatFisher.World;
using UnityEngine;

namespace BeatFisher.Minigame.Traits.Views
{
    /// <summary>
    /// The combo's notes pop in one by one in a column beside the track (read top to bottom), then shrink away before the
    /// dancing starts; each dash flashes a little spark in its saber's color, and now and then comes with a full twirl.
    /// In the pond the bobber does a little step-step.
    /// </summary>
    internal sealed class DancerView : TraitView
    {
        private const float NoteSpacing = 0.09f;
        private const float DashSpinChance = 0.35f;
        private const float DashSpinTime = 0.35f;
        private const float SparkTime = 0.3f;

        private readonly Transform[] _notes = new Transform[DancerFight.MaxMoves];
        private readonly MeshRenderer[] _noteCubes = new MeshRenderer[DancerFight.MaxMoves];
        private readonly float[] _noteScale = new float[DancerFight.MaxMoves];
        private Material _noteUp, _noteDown;
        private float _spin;
        private float _spark;
        private Color _sparkColor;
        private float _sparkY;

        public override void Build(CatchBarParts parts)
        {
            // Little Beat Saber notes beside the track, their arrows the combo the fish will dance
            for (int i = 0; i < _notes.Length; i++)
            {
                var note = new GameObject("DanceNote").transform;
                note.SetParent(parts.Content, false);
                _noteCubes[i] = MeshUtil.Part(PrimitiveType.Cube, note, Vector3.zero, Vector3.zero, new Vector3(0.075f, 0.075f, 0.03f), Color.white, "Cube").GetComponent<MeshRenderer>();
                MeshUtil.Part(PrimitiveType.Cube, note, new Vector3(-0.011f, 0.004f, -0.017f), new Vector3(0f, 0f, 40f), new Vector3(0.034f, 0.01f, 0.004f), Color.white, "ArrowL");
                MeshUtil.Part(PrimitiveType.Cube, note, new Vector3(0.011f, 0.004f, -0.017f), new Vector3(0f, 0f, -40f), new Vector3(0.034f, 0.01f, 0.004f), Color.white, "ArrowR");
                note.gameObject.SetActive(false);
                _notes[i] = note;
            }
        }

        public override void Reset(CatchBarParts parts)
        {
            _spin = _spark = 0f;
            for (int i = 0; i < _notes.Length; i++)
            {
                _noteScale[i] = 0f;
                _notes[i].gameObject.SetActive(false);
            }
        }

        /// <summary>The saber colors paint the notes (down = left saber, up = right, like the game's notes).</summary>
        public override void Dress(CatchBarParts parts)
        {
            _noteDown = MaterialFactory.Opaque(parts.LeftSaber);
            _noteUp = MaterialFactory.Opaque(parts.RightSaber);
        }

        public override void Render(CatchBarParts parts, CatchMinigame game)
        {
            var fight = (DancerFight)game.TraitFight;

            if (fight.Danced != 0)
            {
                if (Random.value < DashSpinChance) _spin = DashSpinTime;
                _spark = SparkTime;
                _sparkColor = fight.Danced > 0 ? parts.RightSaber : parts.LeftSaber;
                _sparkY = parts.FishY;
            }
            if (_spin > 0f)
            {
                _spin -= Time.deltaTime;
                parts.Twirl = 360f * Mathf.SmoothStep(0f, 1f, 1f - Mathf.Max(0f, _spin) / DashSpinTime);
            }

            var combo = fight.Combo;
            int count = combo.Count;
            bool showing = fight.Showing;
            float shown = fight.ShowProgress;
            for (int i = 0; i < _notes.Length; i++)
            {
                bool popped = showing && i < count && shown >= i / (float)count * 0.35f;
                _noteScale[i] = Mathf.MoveTowards(_noteScale[i], popped ? 1f : 0f, Time.deltaTime * 8f);
                var note = _notes[i];
                bool active = _noteScale[i] > 0.01f;
                note.gameObject.SetActive(active);
                if (!active) continue;
                if (i < count)
                {
                    note.localEulerAngles = new Vector3(0f, 0f, combo[i] > 0 ? 0f : 180f);
                    _noteCubes[i].sharedMaterial = combo[i] > 0 ? _noteUp : _noteDown;
                }
                float y = ((count - 1) / 2f - i) * NoteSpacing;
                note.localPosition = new Vector3(-(parts.TrackWidth / 2f + 0.07f), y, -0.03f);
                float s = _noteScale[i];
                note.localScale = Vector3.one * (s + 0.25f * Mathf.Sin(s * Mathf.PI));   // a little overshoot as it pops
            }

            if (_spark > 0f)
            {
                _spark -= Time.deltaTime;
                float t = 1f - Mathf.Max(0f, _spark) / SparkTime;
                parts.Star(0, new Vector3(-0.07f, _sparkY, -0.05f), 0.02f + 0.03f * t, 1f - t, _sparkColor);
            }
            else
            {
                parts.HideStar(0);
            }
        }

        /// <summary>A soft step on each dash of the combo, higher going up.</summary>
        public override void React(TraitReactions reactions, CatchMinigame game)
        {
            int danced = ((DancerFight)game.TraitFight).Danced;
            if (danced != 0)
                reactions.Sfx.Play(SfxKind.Plip, reactions.BobberPosition, 0.3f, danced > 0 ? 1.5f : 1.2f);
        }

        /// <summary>The bobber does a little step-step, then rests.</summary>
        public override void Tell(TraitTell tell)
        {
            if (tell.Time < tell.Next) return;
            bool firstStep = tell.Step++ % 2 == 0;
            tell.Next = tell.Time + (firstStep ? 0.22f : 1.3f + Random.value * 0.5f);
            tell.Bobber.Dip(0.03f);
            if (!firstStep)
                SplashFx.Spawn(tell.WorldRoot, tell.Center, 0.35f, ringCount: 1, dropCount: 0);
        }
    }
}
