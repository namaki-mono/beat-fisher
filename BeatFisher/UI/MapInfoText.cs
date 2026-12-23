using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BeatFisher.BeatSaver;
using BeatFisher.Content;
using UnityEngine;

namespace BeatFisher.UI
{
    /// <summary>
    /// Rich text for a map's details in the style of the game's level detail: shared by the catch panel and the
    /// journal's fish details so both read the same.
    /// </summary>
    internal static class MapInfoText
    {
        public const string Dot = "  <color=#5b708a>·</color>  ";

        public static string Title(string songName, string subName) =>
            Escape(songName) + (string.IsNullOrEmpty(subName) ? "" : $" <size=70%>{Escape(subName)}</size>");

        public static string Artist(string songAuthor, string mapper) =>
            $"{Escape(songAuthor ?? "")} <color=#8fd3ff>[{Escape(mapper)}]</color>";

        /// <summary>Artist [mapper] / duration · BPM / date · votes (rating) / difficulties, as one tightly spaced block.</summary>
        public static string Details(MapDetail map, MapVersion version, string mapper)
        {
            var meta = map.Metadata;
            int seconds = meta?.Duration ?? 0;
            string length = $"<color=#ffffff>{seconds / 60}:{seconds % 60:00}</color>{Dot}<color=#9fb3c8>{meta?.Bpm ?? 0:0.#} BPM</color>";

            var stats = map.Stats;
            int rating = Mathf.RoundToInt((stats?.Score ?? 0f) * 100f);
            string uploaded = map.Uploaded.HasValue ? Loc.Date(map.Uploaded.Value.ToLocalTime(), "BF_FMT_DATE_LONG") : null;
            string votes = (uploaded != null ? $"<color=#9fb3c8>{uploaded}</color>{Dot}" : "") +
                $"<color=#7be08a>{stats?.Upvotes ?? 0} ↑</color>  <color=#ff8080>{stats?.Downvotes ?? 0} ↓</color>  <color=#ffd166>({Loc.Get("BF_FMT_PERCENT", ("n", rating))})</color>";

            // One text block with a tight line height (separate rows each add layout padding)
            // An installed map's files don't have votes
            string votesLine = stats != null ? votes + "\n" : "";
            return $"<line-height=118%>{Artist(meta?.SongAuthorName, mapper)}\n{length}\n{votesLine}{DifficultyLine(version)}";
        }

        public static string DifficultyLine(MapVersion version)
        {
            var diffs = version?.Diffs ?? new List<MapDifficulty>();
            var parts = (version?.StandardDiffs() ?? diffs).Select(d => $"<color={DiffColor(d.Difficulty)}>{DiffName(d.Difficulty)}</color>" +
                (d.Nps > 0f ? $" <size=80%><color=#9fb3c8>{d.Nps:0.0}</color></size>" : ""));
            string line = string.Join(" <color=#5b708a>/</color> ", parts);
            int others = diffs.Select(d => d.Characteristic).Distinct().Count(c => c != "Standard");
            return others > 0 && diffs.Any(d => d.Characteristic == "Standard")
                ? $"{line}\n<color=#9fb3c8>{Loc.Count("BF_MAPINFO_MORE_MODES", others)}</color>"
                : line;
        }

        private static string DiffName(string d)
        {
            switch (d)
            {
                case "Easy":
                case "Normal":
                case "Hard":
                case "Expert":
                case "ExpertPlus":
                    return Loc.Get("BF_FMT_DIFF_" + d.ToUpperInvariant());
                default: return d;
            }
        }

        private static string DiffColor(string d)
        {
            switch (d)
            {
                case "Easy": return "#3cb371";
                case "Normal": return "#59b0f4";
                case "Hard": return "#ff6347";
                case "Expert": return "#e0475f";
                case "ExpertPlus": return "#b36ef5";
                default: return "#ffffff";
            }
        }

        /// <summary>A download's status line: the percent while it downloads (0–0.8 of the progress), then adding it to the songs.</summary>
        public static string DownloadProgress(float progress) => progress < 0.8f
            ? Loc.Get("BF_UI_DOWNLOADING", ("percent", (progress / 0.8f).ToString("P0", Loc.Culture)))
            : Loc.Get("BF_UI_ADDING");

        // Song names can contain '<' which TMP would treat as rich text
        public static string Escape(string s) => (s ?? "").Replace("<", "<​");
    }
}
