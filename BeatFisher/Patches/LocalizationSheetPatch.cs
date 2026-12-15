using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BeatFisher.Content;
using BGLib.Polyglot;
using HarmonyLib;
using UnityEngine;

namespace BeatFisher.Patches
{
    /// <summary>
    /// Adds our text sheet to the game's localization, the same way BSML adds its own. This has to be a plain Harmony patch
    /// applied in the plugin's constructor: the game reads its sheets at startup, before any SiraUtil installer runs.
    /// If it fails the mod still loads; <see cref="Apply"/> just logs why.
    /// </summary>
    [HarmonyPatch(typeof(LocalizationAsyncInstaller), "LoadResourcesBeforeInstall")]
    internal static class LocalizationSheetPatch
    {
        private const string SheetResource = "BeatFisher.Content.strings.csv";

        public static void Apply()
        {
            Loc.External = FromGame;            try
            {
                new Harmony("BeatFisher").CreateClassProcessor(typeof(LocalizationSheetPatch)).Patch();
            }
            catch (Exception ex)
            {
                Plugin.Log.Error($"Couldn't hook the game's localization, so BeatFisher's text may show its keys: {ex}");
            }
        }

        /// <summary>The text in the player's language, or null if the game has no such key (<see cref="Loc"/> then uses our English).</summary>
        private static string FromGame(string key)
        {
            var model = Localization.Instance;
            return model != null && model.KeyExist(key) ? model.GetOrKey(key) : null;
        }

        private static void Prefix(IList<TextAsset> assets)
        {
            try
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(SheetResource))
                using (var reader = new StreamReader(stream))
                    assets.Add(new TextAsset(reader.ReadToEnd()));
                Plugin.Log.Info("Added the text sheet to the game's localization.");
            }
            catch (Exception ex)
            {
                Plugin.Log.Error($"Couldn't add the text sheet: {ex}");
            }
        }
    }
}
