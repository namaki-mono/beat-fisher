using System.Runtime.CompilerServices;
using BeatSaberPlaylistsLib;

namespace BeatFisher.Maps
{
    /// <summary>
    /// The only code that touches BeatSaberPlaylistsLib, which is optional. Its types appear only inside method bodies
    /// (never in fields or signatures), so this class loads fine without the library; <see cref="CaughtPlaylist"/>
    /// calls it only once it knows the library is there.
    /// </summary>
    internal static class PlaylistWriter
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Add(string fileName, string title, string author, string description, MapRef map)
        {
            var manager = PlaylistManager.DefaultManager;
            if (!manager.TryGetPlaylist(fileName, out var playlist) || playlist == null)
                playlist = manager.CreatePlaylist(fileName, title, author, (string)null, description);

            playlist.Add(map.Hash, map.SongName, map.Key, map.Mapper);
            manager.StorePlaylist(playlist);
            manager.RequestRefresh("BeatFisher");
        }
    }
}
