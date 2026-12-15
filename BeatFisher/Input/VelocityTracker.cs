using UnityEngine;

namespace BeatFisher.Input
{
    /// <summary>Tracks a point's recent velocity (used for casts and hook flicks).</summary>
    internal class VelocityTracker
    {
        private const int Capacity = 64;   // holds a cast's 0.4 s look-back at 144 Hz
        private const float Window = 0.2f;

        private readonly Vector3[] _velocities = new Vector3[Capacity];
        private readonly float[] _times = new float[Capacity];
        private int _count;
        private int _head;
        private Vector3 _lastPos;
        private bool _hasLast;

        public void Reset()
        {
            _count = 0;
            _head = 0;
            _hasLast = false;
        }

        public void Sample(Vector3 position, float time, float dt)
        {
            if (_hasLast && dt > 0f)
            {
                _velocities[_head] = (position - _lastPos) / dt;
                _times[_head] = time;
                _head = (_head + 1) % Capacity;
                _count = Mathf.Min(_count + 1, Capacity);
            }
            _lastPos = position;
            _hasLast = true;
        }

        /// <summary>The highest-speed velocity sampled in the last <see cref="Window"/> seconds before <paramref name="now"/>.</summary>
        public Vector3 PeakVelocity(float now)
        {
            Vector3 best = Vector3.zero;
            for (int i = 0; i < _count; i++)
            {
                int idx = (_head - 1 - i + Capacity) % Capacity;
                if (now - _times[idx] > Window) break;
                if (_velocities[idx].sqrMagnitude > best.sqrMagnitude)
                    best = _velocities[idx];
            }
            return best;
        }

        /// <summary>
        /// The average velocity over the last <paramref name="span"/> seconds before <paramref name="now"/>, so a
        /// one-frame tracking blip doesn't count, only movement kept up for a few frames (used for hook flicks).
        /// </summary>
        public Vector3 AverageVelocity(float now, float span)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            for (int i = 0; i < _count; i++)
            {
                int idx = (_head - 1 - i + Capacity) % Capacity;
                if (now - _times[idx] > span) break;
                sum += _velocities[idx];
                n++;
            }
            return n > 0 ? sum / n : Vector3.zero;
        }

        /// <summary>
        /// The fastest <paramref name="span"/>-long average velocity moving toward <paramref name="forward"/> in the last
        /// <paramref name="window"/> seconds, and how long ago it ended (used for casts: a backswing doesn't count).
        /// False if there was none.
        /// </summary>
        public bool BestForwardSwing(float now, float window, float span, Vector3 forward, out Vector3 velocity, out float age)
        {
            velocity = Vector3.zero;
            age = 0f;
            bool found = false;
            for (int i = 0; i < _count; i++)
            {
                int end = (_head - 1 - i + Capacity) % Capacity;
                if (now - _times[end] > window) break;

                Vector3 sum = Vector3.zero;
                int n = 0;
                float covered = 0f;
                for (int j = i; j < _count; j++)
                {
                    int idx = (_head - 1 - j + Capacity) % Capacity;
                    if (_times[end] - _times[idx] > span) break;
                    sum += _velocities[idx];
                    covered = _times[end] - _times[idx];
                    n++;
                }
                // The oldest samples have too little history to average: a blip there would count on its own
                if (covered < span * 0.5f) continue;

                Vector3 average = sum / n;
                if (Vector3.Dot(average, forward) > 0f && average.sqrMagnitude > velocity.sqrMagnitude)
                {
                    velocity = average;
                    age = now - _times[end];
                    found = true;
                }
            }
            return found;
        }
    }
}
