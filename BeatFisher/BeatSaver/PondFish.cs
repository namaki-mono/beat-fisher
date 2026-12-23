using System;
using BeatFisher.Fish;
using UnityEngine;

namespace BeatFisher.BeatSaver
{
    /// <summary>A fish in the pond: a map (from BeatSaver, or an installed one), its cover art and how it will fight. Dispose to free the texture.</summary>
    internal class PondFish : IDisposable
    {
        public MapDetail Map { get; }
        public MapVersion Version { get; }
        public Texture2D Cover { get; private set; }
        public Color CoverColor { get; }
        public FishProfile Profile { get; }
        public FishVariant Species { get; }
        /// <summary>The bait that caught it: the one on when it was stocked.</summary>
        public string BaitId { get; }
        /// <summary>The Genre Lure's genre tag (null for other baits).</summary>
        public string BaitGenre { get; }
        /// <summary>What decided the pond when this fish was stocked (bait, mode, forced family); see Loadout.PondKey.</summary>
        public string PondKey { get; }
        /// <summary>The rod whose perks were applied when this fish was taken from the pond (null until then).</summary>
        public string RodId { get; set; }
        /// <summary>How long the catch bar fight lasted, once it has ended (null until then).</summary>
        public float? FightSeconds { get; set; }
        /// <summary>The casting spot's size and fight change has been applied (once, at the hook).</summary>
        public bool DepthApplied { get; set; }
        /// <summary>The installed map this fish is, or null if it came from BeatSaver.</summary>
        public BeatmapLevel Local { get; set; }
        /// <summary>Song preview, loaded during the fight. Whoever takes it over (the preview player) clears this.</summary>
        public AudioClip Preview { get; set; }

        public PondFish(MapDetail map, MapVersion version, Texture2D cover, FishProfile profile, string baitId, string pondKey,
            string baitGenre = null)
        {
            BaitGenre = baitGenre;
            PondKey = pondKey;
            Map = map;
            Version = version;
            Cover = cover;
            Profile = profile;
            BaitId = baitId;
            Species = Fish.Species.Classify(map, version);
            CoverColor = AverageColor(cover);
        }

        public string SongName => string.IsNullOrEmpty(Map.Metadata?.SongName) ? Map.Name : Map.Metadata.SongName;
        public string Mapper => Map.Metadata?.LevelAuthorName ?? Map.Uploader?.Name ?? "?";

        public Maps.MapRef Ref => new Maps.MapRef
        {
            Key = Map.Id,
            Hash = Version.Hash,
            SongName = SongName,
            Mapper = Mapper,
            DownloadUrl = Version.DownloadUrl,
            CoverUrl = Version.CoverUrl,
        };

        public override string ToString() => $"[{Map.Id}] {SongName} by {Mapper} ({Profile})";

        public void Dispose()
        {
            if (Cover != null)
                UnityEngine.Object.Destroy(Cover);
            if (Preview != null)
                Maps.PreviewAudio.Free(Preview, Local);
            Cover = null;
            Preview = null;
        }

        /// <summary>A vivid version of the cover's average color, used to tint the fish (the caught one and the aquarium's).</summary>
        public static Color AverageColor(Texture2D texture)
        {
            if (texture == null || !texture.isReadable) return new Color(1f, 0.55f, 0.15f);

            var pixels = texture.GetPixels32();
            long r = 0, g = 0, b = 0;
            int count = 0;
            for (int i = 0; i < pixels.Length; i += 13)
            {
                r += pixels[i].r;
                g += pixels[i].g;
                b += pixels[i].b;
                count++;
            }
            var avg = new Color(r / (255f * count), g / (255f * count), b / (255f * count));
            Color.RGBToHSV(avg, out float h, out float s, out float v);
            return Color.HSVToRGB(h, Mathf.Clamp(s * 1.4f, 0.45f, 0.9f), Mathf.Clamp(v * 1.3f, 0.6f, 0.95f));
        }
    }
}
