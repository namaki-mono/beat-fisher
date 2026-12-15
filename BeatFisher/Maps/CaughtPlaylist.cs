using System;
using System.IO;
using BeatFisher.Content;
using BeatFisher.Core;
using IPA.Utilities;

namespace BeatFisher.Maps
{
    /// <summary>
    /// The "Caught Fish" playlist that every kept or played catch is added to. Free Play has its own, so its catches
    /// (which earn no XP when cleared) don't mix with Career's. BeatSaberPlaylistsLib is optional: without it, catches
    /// just aren't added to a playlist. Nothing here names its types; <see cref="PlaylistWriter"/> does that.
    /// </summary>
    internal class CaughtPlaylist
    {
        private const string Author = "BeatFisher";

        private static readonly bool Available = DetectLibrary();

        private static bool _loggedMissing;

        private readonly ModeRules _mode;

        public CaughtPlaylist(ModeRules mode)
        {
            _mode = mode;
        }

        private string FileName => _mode.IsFreePlay ? "BeatFisher_CaughtFish_FreePlay" : "BeatFisher_CaughtFish";
        // In the game's language when the playlist file is first written
        private string Title => Loc.Get(_mode.IsFreePlay ? "BF_PLAYLIST_TITLE_FREE_PLAY" : "BF_PLAYLIST_TITLE");
        private string Description => Loc.Get(_mode.IsFreePlay ? "BF_PLAYLIST_DESC_FREE_PLAY" : "BF_PLAYLIST_DESC");

        /// <summary>
        /// By the DLL and its type, not the plugin id: the library is a DLL in Libs/ with a bare manifest that can
        /// outlive it. The file check comes first because asking for a missing assembly makes BSIPA log a Critical
        /// "No library ... found". Any failure (a broken DLL) counts as not installed.
        /// </summary>
        private static bool DetectLibrary()
        {
            try
            {
                return File.Exists(Path.Combine(UnityGame.LibraryPath, "BeatSaberPlaylistsLib.dll"))
                    && Type.GetType("BeatSaberPlaylistsLib.PlaylistManager, BeatSaberPlaylistsLib", false) != null;
            }
            catch (Exception ex)
            {
                Plugin.Log.Warn($"BeatSaberPlaylistsLib couldn't be loaded: {ex.Message}");
                return false;
            }
        }

        public void Add(MapRef map)
        {
            if (!Available)
            {
                if (!_loggedMissing)
                {
                    _loggedMissing = true;
                    Plugin.Log.Info("BeatSaberPlaylistsLib isn't installed, so catches aren't added to a playlist.");
                }
                return;
            }

            try
            {
                PlaylistWriter.Add(FileName, Title, Author, Description, map);
            }
            catch (Exception ex)
            {
                // Broad on purpose: also covers the library failing to load or an older version missing a method.
                // The map is still downloaded; a playlist problem shouldn't spoil the catch
                Plugin.Log.Warn($"Couldn't add {map} to the {Title} playlist: {ex.Message}");
            }
        }
    }
}
