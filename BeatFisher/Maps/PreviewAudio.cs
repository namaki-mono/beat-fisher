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

        public void Play(AudioClip clip)
        {
            if (clip == null || Player == null) return;
            _playing = clip;
            Player.CrossfadeTo(clip, DefaultVolume, 0f, clip.length, null);
        }

        /// <summary>Fades back to the menu music. The clip is destroyed once the fade is done.</summary>
        public async void Stop(AudioClip clip)
        {
            if (clip == null) return;
            if (_playing == clip && Player != null)
            {
                _playing = null;
                Player.CrossfadeToDefault();
            }
            await Task.Delay(DestroyDelayMs);
            if (clip != null && _playing != clip)
                Object.Destroy(clip);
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
