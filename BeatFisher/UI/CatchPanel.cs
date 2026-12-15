using System;
using BeatFisher.BeatSaver;
using BeatSaberMarkupLanguage;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.FloatingScreen;
using HMUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BeatFisher.UI
{
    internal enum CatchChoice { Play, Keep, Release }

    /// <summary>
    /// The panel shown beside a caught fish: cover art, song details and the Play / Keep / Release choice.
    /// A world-space BSML floating screen, clicked with the hand that isn't holding the rod.
    /// </summary>
    internal class CatchPanel : IDisposable
    {
        private const string ResourceName = "BeatFisher.UI.CatchPanel.bsml";
        private static readonly Vector2 Size = new Vector2(80f, 50f);
        private const float Scale = 0.01f;   // BSML units → meters (1 unit = 1 cm), sized for ~1.2 m away

        private FloatingScreen _screen;
        private Sprite _coverSprite;

#pragma warning disable CS0649 // assigned by BSML
        [UIComponent("cover")] private ImageView _cover;
        [UIComponent("title")] private TextMeshProUGUI _title;
        [UIComponent("details")] private TextMeshProUGUI _details;
        [UIComponent("status")] private TextMeshProUGUI _status;
        [UIComponent("play-button")] private Button _playButton;
        [UIComponent("keep-button")] private Button _keepButton;
        [UIComponent("release-button")] private Button _releaseButton;
#pragma warning restore CS0649

        public event Action<CatchChoice> ChoiceMade;
        public bool Visible => _screen != null && _screen.gameObject.activeSelf;

        public void Show(PondFish fish, Vector3 position, Quaternion rotation)
        {
            EnsureCreated();
            _screen.transform.SetPositionAndRotation(position, rotation);

            if (_coverSprite != null) UnityEngine.Object.Destroy(_coverSprite);
            _coverSprite = fish.Cover != null
                ? Sprite.Create(fish.Cover, new Rect(0, 0, fish.Cover.width, fish.Cover.height), new Vector2(0.5f, 0.5f), 100f)
                : null;
            _cover.sprite = _coverSprite;

            var meta = fish.Map.Metadata;
            _title.text = MapInfoText.Title(fish.SongName, meta?.SongSubName);
            _details.text = MapInfoText.Details(fish.Map, fish.Version, fish.Mapper);

            SetBusy(false, "");
            _screen.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (_screen != null)
                _screen.gameObject.SetActive(false);
        }

        /// <summary>While busy (downloading), the buttons are disabled and the status line explains why.</summary>
        public void SetBusy(bool busy, string status)
        {
            if (_screen == null) return;
            _playButton.interactable = !busy;
            _keepButton.interactable = !busy;
            _releaseButton.interactable = !busy;
            _status.text = status;
        }

        public void Dispose()
        {
            if (_screen != null) UnityEngine.Object.Destroy(_screen.gameObject);
            if (_coverSprite != null) UnityEngine.Object.Destroy(_coverSprite);
        }

        private void EnsureCreated()
        {
            if (_screen != null) return;
            _screen = FloatingScreen.CreateFloatingScreen(Size, false, Vector3.zero, Quaternion.identity);
            _screen.name = "BeatFisher_CatchPanel";
            BSMLParser.Instance.Parse(Utilities.GetResourceContent(typeof(CatchPanel).Assembly, ResourceName), _screen.gameObject, this);
            _screen.transform.localScale = Vector3.one * Scale;
        }

        [UIAction("play")] private void OnPlay() => ChoiceMade?.Invoke(CatchChoice.Play);
        [UIAction("keep")] private void OnKeep() => ChoiceMade?.Invoke(CatchChoice.Keep);
        [UIAction("release")] private void OnRelease() => ChoiceMade?.Invoke(CatchChoice.Release);
    }
}
