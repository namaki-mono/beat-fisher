using UnityEngine;

namespace BeatFisher.World
{
    /// <summary>
    /// Keeps an object facing the player's head, turning only around the vertical axis
    /// (or, with <see cref="Pitch"/>, also tilting up or down toward the head).
    /// </summary>
    internal class Billboard : MonoBehaviour
    {
        public bool Pitch;

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var away = transform.position - cam.transform.position;
            if (!Pitch) away.y = 0f;
            if (away.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
    }
}
