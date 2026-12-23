using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Zenject;

namespace BeatFisher.Maps
{
    /// <summary>Plays a song preview through the menu's music player, then hands the music back.</summary>
    internal class PreviewAudio : ITickable
    {
        // Music volume offset (dB) for previews. The game gives custom songs -5 (its loudness correction for an unknown
        // level), which sounded clearly quieter than the menu music around it, so previews play at full level like the menu music.
        private const float DefaultVolume = 0f;
        private const int DestroyDelayMs = 3000;          // let the crossfade finish before freeing the clip

        private SongPreviewPlayer _player;
        private AudioClip _playing;
        private AudioSource[] _sources;

        public PreviewAudio([InjectOptional] SongPreviewPlayer player)
        {
            _player = player;
        }

        private SongPreviewPlayer Player =>
            _player != null ? _player : (_player = Resources.FindObjectsOfTypeAll<SongPreviewPlayer>().FirstOrDefault());

        /// <param name="start">Where to start, in seconds.</param>
        /// <param name="length">How long to play, or 0 for the rest of the clip.</param>
        public void Play(AudioClip clip, float start = 0f, float length = 0f)
        {
            if (clip == null || Player == null) return;
            _playing = clip;
            if (start < 0f || start >= clip.length) start = 0f;
            float rest = clip.length - start;
            Player.CrossfadeTo(clip, DefaultVolume, start, length > 0f ? Mathf.Min(length, rest) : rest, null);
        }

        /// <summary>Fades back to the menu music. The clip is freed once the fade is done.</summary>
        /// <param name="level">The installed map the clip came from, or null for a downloaded one.</param>
        public async void Stop(AudioClip clip, BeatmapLevel level)
        {
            if (clip == null) return;
            if (_playing == clip && Player != null)
            {
                _playing = null;
                Player.CrossfadeToDefault();
            }
            await Task.Delay(DestroyDelayMs);
            // An installed map's clip is always given back: if it's playing again, that catch has its own claim on it
            if (level != null || (clip != null && _playing != clip))
                Free(clip, level);
        }

        /// <summary>Destroys a downloaded clip. An installed map's is shared with the game's song list, so it's given back instead.</summary>
        public static void Free(AudioClip clip, BeatmapLevel level)
        {
            if (level != null) level.previewMediaData.UnloadPreviewAudioClip();
            else Object.Destroy(clip);
        }

        /// <summary>
        /// The player only goes back to the menu music after the clip's reported length, which downloaded MP3s can
        /// overstate, leaving silence. So when the preview has actually stopped playing, bring the music back.
        /// </summary>
        public void Tick()
        {
            if (_playing == null || Player == null || Player._isActiveChannelPaused) return;
            if (_sources == null) _sources = Player.GetComponentsInChildren<AudioSource>(true);

            var source = _sources.FirstOrDefault(s => s != null && s.clip == _playing);
            if (source == null)
            {
                // The player already moved on by itself
                _playing = null;
            }
            else if (!source.isPlaying)
            {
                _playing = null;
                Player.CrossfadeToDefault();
            }
        }
    }
}
