using System;
using System.Threading;
using BeatFisher.Content;
using BeatFisher.BeatSaver;
using BeatFisher.Data;
using BeatFisher.Feedback;
using BeatFisher.Input;
using BeatFisher.Maps;
using BeatFisher.UI;
using BeatFisher.World;
using UnityEngine;
using Zenject;

namespace BeatFisher.Core.Fishing
{
    /// <summary>
    /// What becomes of a fish: on the hook with its panel and song (Play / Keep / Release), downloaded, tossed back, gone in a
    /// leap, or lost. Records every outcome in the journal, and owns the song previews and the fish in flight.
    /// </summary>
    internal class CatchResolver : IInitializable, IDisposable
    {
        private readonly FishingContext _context;
        private readonly HandInput _input;
        private readonly FishingWorld _world;
        private readonly Sfx _sfx;
        private readonly BeatSaverClient _client;
        private readonly MapDownloader _downloader;
        private readonly CaughtPlaylist _playlist;
        private readonly LevelNavigator _navigator;
        private readonly PreviewAudio _previewAudio;
        private readonly CatchHistory _history;
        private readonly CatchPanel _panel;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        // A fish being tossed back, stowed or leaping: the visual needs its cover until the flight ends
        private PondFish _releasedFish;

        public CatchResolver(FishingContext context, HandInput input, FishingWorld world, Sfx sfx, BeatSaverClient client, MapDownloader downloader,
            CaughtPlaylist playlist, LevelNavigator navigator, PreviewAudio previewAudio, CatchHistory history, CatchPanel panel)
        {
            _context = context;
            _input = input;
            _world = world;
            _sfx = sfx;
            _client = client;
            _downloader = downloader;
            _playlist = playlist;
            _navigator = navigator;
            _previewAudio = previewAudio;
            _history = history;
            _panel = panel;
        }

        /// <summary>A kept or played fish is downloading.</summary>
        public bool Resolving { get; private set; }

        /// <summary>Raised when Play needs the rod back on its stand, which brings the panels back: the song list must be visible.</summary>
        public event Action PutRodBackRequested;

        public void Initialize()
        {
            _world.CaughtFish.Splashed += OnReleasedFishSplashed;
            _world.CaughtFish.FlightFinished += ClearFlight;
            _panel.ChoiceMade += OnPanelChoice;
        }

        public void Dispose()
        {
            _cts.Cancel();
            _world.CaughtFish.Splashed -= OnReleasedFishSplashed;
            _world.CaughtFish.FlightFinished -= ClearFlight;
            _panel.ChoiceMade -= OnPanelChoice;
            if (_context.CurrentFish != null) EndPreview(_context.CurrentFish);
            _context.CurrentFish?.Dispose();
            _releasedFish?.Dispose();
        }

        /// <summary>The fish is on the hook: show it, play its song and offer Play / Keep / Release.</summary>
        public void ShowOnHook()
        {
            var fish = _context.CurrentFish;
            var primary = fish.Species;
            string newLabel = primary == null ? null
                : !_history.HasLanded(primary.Family) ? Loc.Get("BF_POP_NEW_SPECIES")
                : !_history.HasLanded(primary) ? Loc.Get("BF_POP_NEW") : null;
            _world.CaughtFish.Show(fish, _world.Bobber.transform, newLabel);
            _sfx.Play(SfxKind.Plop, _world.Rod.Tip.position, 0.6f, 1.4f);

            // Panel off to the side of the fish (away from the rod hand) and facing the player, leaving the view
            // out to the lake clear for the catch pop
            Vector3 head = _input.HeadPosition;
            Vector3 forward = _input.HeadRotation * Vector3.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float side = _context.RodHand == Hand.Left ? 1f : -1f;
            Vector3 panelPos = head + forward * 1.1f + right * (0.75f * side) + Vector3.down * 0.25f;
            _panel.Show(fish, panelPos, Quaternion.LookRotation(panelPos - head));

            if (fish.Preview != null)
                PlayPreview(fish);
            _context.SetState(FishingState.FishOnHook);
        }

        private async void OnPanelChoice(CatchChoice choice)
        {
            if (_context.State != FishingState.FishOnHook || _context.CurrentFish == null || Resolving) return;

            if (choice == CatchChoice.Release)
            {
                Release();
                return;
            }

            var fish = _context.CurrentFish;
            Resolving = true;
            _panel.SetBusy(true, Loc.Get("BF_POP_REELING"));
            try
            {
                var level = await _downloader.DownloadAndLoad(fish.Ref, p => _panel.SetBusy(true, MapInfoText.DownloadProgress(p)), _cts.Token);
                if (_context.CurrentFish != fish) return;   // session changed underneath us (e.g. menu reloaded)

                _playlist.Add(fish.Ref);
                _history.Record(fish, choice == CatchChoice.Play ? CatchOutcome.Played : CatchOutcome.Kept);
                StowCatch(fish);
                Plugin.Log.Info($"{(choice == CatchChoice.Play ? "Playing" : "Kept")}: {fish}");

                if (choice == CatchChoice.Play)
                {
                    PutRodBackRequested?.Invoke();
                    _navigator.OpenInSolo(level);
                }
                else
                {
                    FloatingText.Spawn(_world.Root, _world.Rod.Tip.position + Vector3.up * 0.2f, $"{Loc.Get("BF_POP_KEPT")}\n<size=60%>{Loc.Get("BF_POP_KEPT_WHERE")}</size>", FishingPops.Hooked, 0.9f);
                    _context.SetState(FishingState.RodHeld);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Plugin.Log.Error($"Couldn't download {fish}: {ex}");
                if (_context.CurrentFish == fish)
                    _panel.SetBusy(false, $"<color=#ff8080>{Loc.Get("BF_UI_DOWNLOAD_FAILED")}</color>");
            }
            finally
            {
                Resolving = false;
            }
        }

        /// <summary>Kept/played: the fish hops into the bucket at the player's side.</summary>
        private void StowCatch(PondFish fish)
        {
            _panel.Hide();
            EndPreview(fish);
            Vector3 right = _input.HeadRotation * Vector3.right;
            right.y = 0f;
            Vector3 bucket = _input.HeadPosition + Vector3.down * 0.9f + right.normalized * (_context.RodHand == Hand.Left ? -0.3f : 0.3f);
            _world.CaughtFish.Stow(bucket);
            _sfx.Play(SfxKind.Jingle, bucket, 0.8f, 1.2f);
            HandOffToFlight(fish);
        }

        /// <summary>Tosses the caught fish back into the lake (nothing is downloaded).</summary>
        public void Release()
        {
            if (_context.CurrentFish == null) return;
            var fish = _context.CurrentFish;

            // Land it a few meters out, in the direction the player is facing
            Vector3 forward = _input.HeadRotation * Vector3.forward;
            forward.y = 0f;
            Vector3 point = _input.HeadPosition + forward.normalized * 3.5f;
            point.y = Lake.SurfaceY;
            if (!Lake.Contains(point))
                point = new Vector3(Lake.Center.x, Lake.SurfaceY, Lake.Center.z - Lake.RadiusZ + Mathf.Min(2f, Lake.RadiusZ * 0.5f));

            _panel.Hide();
            EndPreview(fish);
            _world.CaughtFish.Release(point);
            _history.Record(fish, CatchOutcome.Released);
            Plugin.Log.Info($"Released: {fish}");
            HandOffToFlight(fish);
            if (_context.State == FishingState.FishOnHook)
                _context.SetState(FishingState.RodHeld);
        }

        /// <summary>The fish escaped the fight: it leaps once, showing its map, and is gone.</summary>
        public void GotAway(Vector3 bobberPos)
        {
            var fish = _context.CurrentFish;
            if (fish == null) return;
            _history.Record(fish, CatchOutcome.Escaped);
            EndPreview(fish);

            // Leap away from the player, a little to the side
            Vector3 away = bobberPos - _input.HeadPosition;
            away.y = 0f;
            away = away.normalized;
            Vector3 to = bobberPos + away * 1.2f + Vector3.Cross(Vector3.up, away) * 0.6f;
            to.y = Lake.SurfaceY;
            _world.CaughtFish.Leap(fish, bobberPos, to);
            HandOffToFlight(fish);
        }

        /// <summary>A fish that was never landed (spooked, missed, lost when the rod was put down).</summary>
        public void Discard(CatchOutcome outcome)
        {
            if (_context.CurrentFish == null) return;
            _history.Record(_context.CurrentFish, outcome);
            EndPreview(_context.CurrentFish);
            _context.CurrentFish.Dispose();
            _context.CurrentFish = null;
        }

        /// <summary>The fish on the line slips off unrecorded (the game mode changed under it).</summary>
        public void DropUnrecorded()
        {
            if (_context.CurrentFish == null) return;
            EndPreview(_context.CurrentFish);
            _context.CurrentFish.Dispose();
            _context.CurrentFish = null;
        }

        /// <summary>The fish visual now owns this fish until its flight ends (keeps the cover texture alive).</summary>
        private void HandOffToFlight(PondFish fish)
        {
            _releasedFish?.Dispose();
            _releasedFish = fish;
            if (_context.CurrentFish == fish)
                _context.CurrentFish = null;
        }

        private void OnReleasedFishSplashed(Vector3 point)
        {
            SplashFx.Spawn(_world.Root, point, 1f);
            _sfx.Play(SfxKind.Plop, point, 1f, 0.9f);
        }

        public void ClearFlight()
        {
            _releasedFish?.Dispose();
            _releasedFish = null;
        }

        /// <summary>Starts loading the song preview (downloaded, or an installed map's own song) during the fight, so it's ready when the fish lands.</summary>
        public async void LoadPreview(PondFish fish)
        {
            if (fish.Local == null && string.IsNullOrEmpty(fish.Version.PreviewUrl)) return;
            try
            {
                var clip = fish.Local != null
                    ? await fish.Local.previewMediaData.GetPreviewAudioClip()
                    : await _client.DownloadAudio(fish.Version.PreviewUrl, _cts.Token);
                if (_context.CurrentFish != fish || clip == null)
                {
                    PreviewAudio.Free(clip, fish.Local);
                    return;
                }
                fish.Preview = clip;
                if (_context.State == FishingState.FishOnHook)
                    PlayPreview(fish);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Plugin.Log.Warn($"Couldn't load the preview for {fish}: {ex.Message}");
            }
        }

        private void PlayPreview(PondFish fish)
        {
            _previewAudio.Play(fish.Preview, fish.Local?.previewStartTime ?? 0f, fish.Local?.previewDuration ?? 0f);
        }

        private void EndPreview(PondFish fish)
        {
            if (fish.Preview == null) return;
            _previewAudio.Stop(fish.Preview, fish.Local);   // fades out, then frees the clip
            fish.Preview = null;
        }
    }
}
