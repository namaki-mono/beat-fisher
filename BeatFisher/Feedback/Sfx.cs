using System;
using BeatFisher.Configuration;
using UnityEngine;
using Zenject;

namespace BeatFisher.Feedback
{
    internal enum SfxKind
    {
        Plop,     // bobber lands
        Plip,     // nibble
        Ding,     // bite! (with the "!")
        Hook,     // fish hooked
        Spook,    // fish scared off / got away
        Click,    // reel click
        Jingle,   // caught!
        Snap,     // line snaps, fish escapes
        Fanfare,  // angler level up
    }

    /// <summary>
    /// Placeholder sound effects synthesized at load time, so no audio files need shipping yet.
    /// Swap for real clips later; callers only use <see cref="Play"/>.
    /// </summary>
    internal class Sfx : IInitializable, IDisposable
    {
        private const int SampleRate = 44100;

        private readonly PluginConfig _config;
        private AudioClip[] _clips;
        private GameObject _go;
        private AudioSource _source;

        public Sfx(PluginConfig config)
        {
            _config = config;
        }

        public void Initialize()
        {
            _go = new GameObject("BeatFisher_Sfx");
            _source = _go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0.5f;          // some direction, but distant bobbers stay audible
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 4f;
            _source.maxDistance = 60f;

            _clips = new[]
            {
                Synth("Plop", 0.18f, t => Sweep(t, 0.18f, 650f, 140f) * Decay(t, 0.06f) + Noise() * 0.15f * Decay(t, 0.02f)),
                Synth("Plip", 0.07f, t => Sweep(t, 0.07f, 1300f, 900f) * Decay(t, 0.025f)),
                Synth("Ding", 0.7f, t => (Sine(t, 1568f) + 0.45f * Sine(t, 3136f) + 0.25f * Sine(t, 2349f)) * 0.6f * Decay(t, 0.22f) * Attack(t, 0.004f)),
                Synth("Hook", 0.22f, t => (Sweep(t, 0.22f, 300f, 1400f) * 0.7f + Noise() * 0.2f) * Decay(t, 0.12f) * Attack(t, 0.01f)),
                Synth("Spook", 0.3f, t => Sweep(t, 0.3f, 700f, 220f) * Decay(t, 0.15f) * Attack(t, 0.01f)),
                Synth("Click", 0.02f, t => Noise() * Decay(t, 0.004f)),
                Synth("Jingle", 0.75f, Jingle),
                Synth("Snap", 0.25f, t => (Noise() * 0.6f * Decay(t, 0.015f)) + Sweep(t, 0.25f, 500f, 120f) * 0.5f * Decay(t, 0.08f)),
                Synth("Fanfare", 1.5f, Fanfare),
            };
        }

        public void Dispose()
        {
            if (_go != null) UnityEngine.Object.Destroy(_go);
            if (_clips == null) return;
            foreach (var clip in _clips)
                UnityEngine.Object.Destroy(clip);
        }

        public void Play(SfxKind kind, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            if (_source == null) return;
            _go.transform.position = position;
            _source.pitch = pitch;
            _source.PlayOneShot(_clips[(int)kind], volume * _config.SfxVolume);
        }

        private static readonly System.Random Rng = new System.Random();
        private static float Noise() => (float)(Rng.NextDouble() * 2.0 - 1.0);
        private static float Sine(float t, float freq) => Mathf.Sin(2f * Mathf.PI * freq * t);
        private static float Decay(float t, float tau) => Mathf.Exp(-t / tau);
        private static float Attack(float t, float time) => Mathf.Clamp01(t / time);

        // Exponential frequency sweep with correct phase (integrated frequency)
        private static float Sweep(float t, float duration, float from, float to)
        {
            float k = Mathf.Log(to / from) / duration;
            float phase = 2f * Mathf.PI * from * (Mathf.Exp(k * t) - 1f) / k;
            return Mathf.Sin(phase);
        }

        // Rising major arpeggio (C6 E6 G6 C7), each note a little bell
        private static float Jingle(float t)
        {
            float[] notes = { 1047f, 1319f, 1568f, 2093f };
            const float step = 0.1f;
            float sum = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                float local = t - i * step;
                if (local < 0f) break;
                float tau = i == notes.Length - 1 ? 0.25f : 0.12f;
                sum += (Sine(local, notes[i]) + 0.3f * Sine(local, notes[i] * 2f)) * Decay(local, tau) * Attack(local, 0.004f);
            }
            return sum * 0.5f;
        }

        // "Ta-ta-ta-taaa!": three quick G5 pips, then a ringing C major chord
        private static float Fanfare(float t)
        {
            const float step = 0.11f;
            float sum = 0f;
            for (int i = 0; i < 3; i++)
            {
                float local = t - i * step;
                if (local < 0f) break;
                sum += (Sine(local, 784f) + 0.35f * Sine(local, 1568f)) * Decay(local, 0.06f) * Attack(local, 0.004f);
            }
            float chordT = t - 3 * step;
            if (chordT >= 0f)
            {
                float[] chord = { 1047f, 1319f, 1568f, 2093f };
                foreach (float f in chord)
                    sum += (Sine(chordT, f) + 0.25f * Sine(chordT, f * 2f)) * 0.3f * Decay(chordT, 0.45f) * Attack(chordT, 0.01f);
            }
            return sum * 0.5f;
        }

        private static AudioClip Synth(string name, float duration, Func<float, float> wave)
        {
            int count = Mathf.CeilToInt(duration * SampleRate);
            var data = new float[count];
            for (int i = 0; i < count; i++)
                data[i] = Mathf.Clamp(wave(i / (float)SampleRate), -1f, 1f) * 0.8f;

            var clip = AudioClip.Create($"BeatFisher_{name}", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
