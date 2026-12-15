using System;
using BeatFisher.Configuration;
using BeatFisher.Minigame;
using BeatFisher.World;
using UnityEngine;
using Zenject;

namespace BeatFisher.Core
{
    /// <summary>Builds the lake, rod, bobber and line when the menu loads, and tears them down with it.</summary>
    internal class FishingWorld : IInitializable, IDisposable
    {
        public Transform Root { get; private set; }
        public Lake Lake { get; private set; }
        public Rod Rod { get; private set; }
        public Bobber Bobber { get; private set; }
        public FishingLine Line { get; private set; }
        public ExclamationPopup Exclamation { get; private set; }
        public CatchBarView CatchBar { get; private set; }
        public FishVisual CaughtFish { get; private set; }
        public TraitTell TraitTell { get; private set; }
        public PierSign PierSign { get; private set; }

        /// <summary>
        /// False if building the world failed (say, on a game version that changed an API we use). Every service that ticks
        /// against the world checks it, so a failed build doesn't throw every frame. Services that use missing parts in
        /// Initialize, Dispose or event handlers can still log their own errors: this is a safety net, not a fallback mode.
        /// </summary>
        public bool IsBuilt { get; private set; }

        private readonly PluginConfig _config;

        public FishingWorld(PluginConfig config)
        {
            _config = config;
        }

        public void Initialize()
        {
            Root = new GameObject("BeatFisher").transform;
            try
            {
                Build();
                IsBuilt = true;
            }
            catch (Exception ex)
            {
                Plugin.Log.Error($"Couldn't build the fishing world on this game version ({Application.version}), so fishing is off: {ex}");
                Root.gameObject.SetActive(false);
            }
        }

        /// <summary>The lake, its dock and plants, and the life on it: rebuilt as a whole when the Pond Size changes.</summary>
        public Transform Scenery { get; private set; }
        /// <summary>The shape <see cref="Scenery"/> was built for (Mini's X / Z sliders only move it).</summary>
        public PondShape SceneryShape { get; private set; }

        private void Build()
        {
            BuildScenery(PondShape.For(_config.PondSize, _config.MiniPondX, _config.MiniPondZ));
            Rod = Rod.Create(Root);
            Bobber = Bobber.Create(Root);
            Bobber.Hang(Rod.Tip);
            Line = FishingLine.Create(Root, Rod.Tip, Bobber);
            Exclamation = ExclamationPopup.Create(Root);
            CatchBar = CatchBarView.Create(Root);
            CaughtFish = FishVisual.Create(Root);
            TraitTell = TraitTell.Create(Root, Bobber);
            PierSign = PierSign.Create(Root);
        }

        /// <summary>Throws the scenery away and builds it again for a pond shape (which becomes <see cref="Lake.Shape"/>).</summary>
        public void BuildScenery(PondShape shape)
        {
            if (Scenery != null) UnityEngine.Object.Destroy(Scenery.gameObject);
            Lake.Shape = shape;
            SceneryShape = shape;
            Scenery = new GameObject("Scenery").transform;
            Scenery.SetParent(Root, false);
            Lake = Lake.Create(Scenery);
            LakeDecor.Build(Lake.transform, Scenery, shape);
            LakeLife.Create(Scenery);
        }

        /// <summary>Moves the scenery to a shape of the same size (Mini's X / Z sliders), without rebuilding it.</summary>
        public void MoveScenery(PondShape shape)
        {
            Lake.Shape = shape;
            Scenery.localPosition = shape.Center - SceneryShape.Center;
        }

        public void Dispose()
        {
            if (Root != null)
                UnityEngine.Object.Destroy(Root.gameObject);
            ShaderTest.Clear();
            CoverImage.ClearCache();
            SplashFx.ClearCache();
            FloatingText.ClearCache();
            MaterialFactory.Clear();
        }
    }
}
