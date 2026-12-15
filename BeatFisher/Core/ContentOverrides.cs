using System;
using System.IO;
using BeatFisher.Configuration;
using BeatFisher.Content;
using IPA.Utilities;

namespace BeatFisher.Core
{
    /// <summary>
    /// Developer Mode's content overrides: files in UserData/BeatFisher/Content/ (balance.json, rods.json, baits.json, ladder.json,
    /// strings.csv) that merge over the embedded ones, so content can be tried without a rebuild. Without Developer Mode they're
    /// ignored, so leftovers never touch a player's game.
    /// </summary>
    internal static class ContentOverrides
    {
        private static string Folder => Path.Combine(UnityGame.UserDataPath, "BeatFisher", "Content");

        /// <summary>
        /// Puts the embedded content plus any overrides in force, and says how it went. Bad overrides change nothing:
        /// what was in force stays, and the log has every error.
        /// </summary>
        public static string Reload()
        {
            bool developer = PluginConfig.Instance.DeveloperMode;
            string balance, rods, baits, ladder, strings;
            try
            {
                balance = developer ? Read("balance.json") : null;
                rods = developer ? Read("rods.json") : null;
                baits = developer ? Read("baits.json") : null;
                ladder = developer ? Read("ladder.json") : null;
                strings = developer ? Read("strings.csv") : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Plugin.Log.Error($"Couldn't read the content overrides: {ex.Message}");
                return "<color=#ff8080>Couldn't read the override files. Nothing changed.</color>";
            }

            if (!ContentDb.TryApply(balance, rods, baits, ladder, strings, out var errors))
            {
                foreach (string error in errors) Plugin.Log.Error(error);
                return $"<color=#ff8080>{errors.Count} content error(s), nothing changed. See the log.</color>";
            }
            bool overridden = balance != null || rods != null || baits != null || ladder != null || strings != null;
            return overridden ? "<color=#8be08a>Content overrides applied.</color>" : "Content: using the built-in files.";
        }

        private static string Read(string file)
        {
            string path = Path.Combine(Folder, file);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
    }
}
