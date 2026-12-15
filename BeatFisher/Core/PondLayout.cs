using BeatFisher.Configuration;
using BeatFisher.Core.Fishing;
using BeatFisher.World;
using Zenject;

namespace BeatFisher.Core
{
    /// <summary>
    /// Follows the Pond Size setting (and Mini's X / Z sliders) live: rebuilds the lake's scenery for a new size, or just
    /// moves it for a new Mini spot. Waits until no cast is out, so a flight, bite or fight never loses its water.
    /// The dock's pieces read <see cref="Lake.Shape"/> to hide themselves in Mini.
    /// </summary>
    internal class PondLayout : ITickable
    {
        private readonly PluginConfig _config;
        private readonly FishingWorld _world;
        private readonly FishingContext _context;
        private bool? _dockShown;

        public PondLayout(PluginConfig config, FishingWorld world, FishingContext context)
        {
            _config = config;
            _world = world;
            _context = context;
        }

        public void Tick()
        {
            if (!_world.IsBuilt) return;
            // The world's own dock pieces: the pier sign goes, the rod stand steps down onto the floor
            bool hasDock = Lake.Shape.HasDock;
            if (hasDock != _dockShown)
            {
                _dockShown = hasDock;
                _world.PierSign.gameObject.SetActive(hasDock);
                _world.Rod.SetOnDock(hasDock);
            }

            if (_context.State != FishingState.Idle) return;
            var wanted = PondShape.For(_config.PondSize, _config.MiniPondX, _config.MiniPondZ);
            var current = Lake.Shape;
            if (wanted.SameExceptCenter(current) && wanted.Center == current.Center) return;

            if (wanted.SameExceptCenter(_world.SceneryShape))
                _world.MoveScenery(wanted);
            else
            {
                _world.BuildScenery(wanted);
                Plugin.Log.Info($"Pond size: {wanted.Size}");
            }
        }
    }
}
