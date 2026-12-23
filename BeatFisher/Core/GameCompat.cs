using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BeatFisher.BeatSaver;
using UnityEngine;
using UnityEngine.XR;
using Zenject;

namespace BeatFisher.Core
{
    /// <summary>
    /// The game types and members that moved or were renamed between supported versions (Beat Saber 1.47 changed these), looked
    /// up by name so one DLL runs on all of them. Whatever a version lacks is logged once and turns off only what needs it.
    /// </summary>
    internal static class GameCompat
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly HashSet<string> Reported = new HashSet<string>();

        // ---- Finished levels

        /// <summary>The parts of a finished level that are read differently between versions.</summary>
        internal class FinishedLevel
        {
            public bool Cleared;
            public bool Practice;
            public BeatmapLevel Level;
            public int ModifiedScore;
            /// <summary>The map as played, or null if the game doesn't have it loaded.</summary>
            public IReadonlyBeatmapData Data;
            /// <summary>The played difficulty's summary, or null.</summary>
            public BeatmapBasicData Basic;
        }

        /// <summary>Reads a finished level, or returns null (logged once) if this game version can't be read.</summary>
        /// <param name="setup">StandardLevelScenesTransitionSetupDataSO, or StandardLevelScenesTransitionSetupData from 1.47.</param>
        public static FinishedLevel ReadFinishedLevel(object setup, LevelCompletionResults results)
        {
            try
            {
                var level = (BeatmapLevel)Read(setup, "beatmapLevel");
                return new FinishedLevel
                {
                    Cleared = Read(results, "levelEndStateType").ToString() == "Cleared",
                    Practice = Read(setup, "practiceSettings") != null,
                    Level = level,
                    ModifiedScore = (int)(Find(results.GetType(), "modifiedScore") != null
                        ? Read(results, "modifiedScore")
                        : Read(Read(results, "score"), "modified")),   // 1.47
                    Data = (IReadonlyBeatmapData)Read(setup, "transformedBeatmapData"),
                    Basic = level == null ? null : ReadBasicData(level, Read(setup, "beatmapKey")),
                };
            }
            catch (Exception ex)
            {
                Report("finished levels", "clearing a caught map won't pay XP", ex);
                return null;
            }
        }

        private static BeatmapBasicData ReadBasicData(BeatmapLevel level, object key)
        {
            var overloads = typeof(BeatmapLevel).GetMethods(Instance).Where(m => m.Name == "GetDifficultyBeatmapData").ToList();
            var byKey = overloads.FirstOrDefault(m => m.GetParameters().Length == 1);   // 1.47
            if (byKey != null) return (BeatmapBasicData)byKey.Invoke(level, new[] { key });
            var byParts = overloads.First(m => m.GetParameters().Length == 2);
            return (BeatmapBasicData)byParts.Invoke(level, new[] { Read(key, "beatmapCharacteristic"), Read(key, "difficulty") });
        }

        // ---- Map difficulties

        /// <summary>Whether this is a Standard difficulty (both hands). False, logged once, if this game version can't be read.</summary>
        public static bool IsStandard(BeatmapKey key)
        {
            try
            {
                return Characteristic(key) == "Standard";
            }
            catch (Exception ex)
            {
                Report("map characteristics", "Play may not open on the Standard difficulty", ex);
                return false;
            }
        }

        /// <summary>A level's difficulties without note counts (the game doesn't know a custom map's). Empty, logged once, if this game version can't be read.</summary>
        public static List<MapDifficulty> Difficulties(BeatmapLevel level)
        {
            try
            {
                return level.GetBeatmapKeys().Select(key => new MapDifficulty
                {
                    Characteristic = Characteristic(key),
                    Difficulty = Read(key, "difficulty").ToString(),
                    Njs = ReadBasicData(level, key)?.noteJumpMovementSpeed ?? 0f,
                }).ToList();
            }
            catch (Exception ex)
            {
                Report("map difficulties", "installed maps show none", ex);
                return new List<MapDifficulty>();
            }
        }

        /// <summary>A custom level's cover file, or null if it has none or (logged once) this game version can't be read.</summary>
        public static string CoverPath(BeatmapLevel level)
        {
            try
            {
                return (string)Read(level.previewMediaData, "_coverSpritePath");
            }
            catch (Exception ex)
            {
                Report("cover files", "installed maps have no cover", ex);
                return null;
            }
        }

        // A BeatmapCharacteristicSO on 1.40 and 1.44, an enum on 1.47
        private static string Characteristic(BeatmapKey key) => (Find(typeof(BeatmapKey), "beatmapCharacteristic") != null
            ? Read(Read(key, "beatmapCharacteristic"), "serializedName")
            : Read(key, "characteristic")).ToString();

        // ---- Haptics

        /// <summary>
        /// The game's haptics manager (moved to the BeatSaber.Haptics assembly in 1.47): plays a rumble of a fixed duration and strength.
        /// </summary>
        internal class HapticsPlayer
        {
            private readonly Action<XRNode, object> _play;
            private readonly Type _presetType;

            private HapticsPlayer(Action<XRNode, object> play, Type presetType)
            {
                _play = play;
                _presetType = presetType;
            }

            /// <summary>The menu's haptics manager, or null (logged once) if there is none.</summary>
            public static HapticsPlayer Find(DiContainer container)
            {
                try
                {
                    // The old home first: HMLib exists on every version, while asking for a missing assembly makes BSIPA log an error
                    var type = Type.GetType("HapticFeedbackManager, HMLib", false)
                        ?? Type.GetType("BeatSaber.Haptics.HapticFeedbackManager, BeatSaber.Haptics", false)
                        ?? throw new TypeLoadException("no HapticFeedbackManager");
                    var manager = container.TryResolve(type) as UnityEngine.Object;
                    if (manager == null) manager = Resources.FindObjectsOfTypeAll(type).FirstOrDefault();
                    if (manager == null) throw new InvalidOperationException("no HapticFeedbackManager in the menu");

                    var method = type.GetMethod("PlayHapticFeedback", Instance) ?? throw new MissingMethodException(type.Name, "PlayHapticFeedback");
                    var presetType = method.GetParameters()[1].ParameterType;
                    var play = (Action<XRNode, object>)typeof(HapticsPlayer).GetMethod(nameof(Bind), BindingFlags.Static | BindingFlags.NonPublic)
                        .MakeGenericMethod(presetType).Invoke(null, new object[] { manager, method });
                    return new HapticsPlayer(play, presetType);
                }
                catch (Exception ex)
                {
                    Report("haptics", "there's no rumble", ex);
                    return null;
                }
            }

            private static Action<XRNode, object> Bind<TPreset>(object manager, MethodInfo method) where TPreset : class
            {
                var play = (Action<XRNode, TPreset>)Delegate.CreateDelegate(typeof(Action<XRNode, TPreset>), manager, method);
                return (node, preset) => play(node, (TPreset)preset);
            }

            /// <summary>A preset for <see cref="Play"/>; the caller destroys it.</summary>
            public ScriptableObject CreatePreset(float duration, float strength)
            {
                var preset = ScriptableObject.CreateInstance(_presetType);
                Write(preset, "_duration", duration);
                Write(preset, "_strength", strength);
                Write(preset, "_frequency", 0.5f);
                Write(preset, "_useAdvancedHapticsOnSupportedPlatforms", false);
                return preset;
            }

            public void Play(XRNode node, ScriptableObject preset) => _play(node, preset);
        }

        // ---- Lookups

        private static MemberInfo Find(Type type, string name)
        {
            // Base types one by one: private members aren't inherited in reflection
            for (var t = type; t != null; t = t.BaseType)
            {
                var member = (MemberInfo)t.GetProperty(name, Instance | BindingFlags.DeclaredOnly) ?? t.GetField(name, Instance | BindingFlags.DeclaredOnly);
                if (member != null) return member;
            }
            return null;
        }

        private static object Read(object target, string name)
        {
            switch (Find(target.GetType(), name))
            {
                case PropertyInfo property: return property.GetValue(target);
                case FieldInfo field: return field.GetValue(target);
                default: throw new MissingMemberException(target.GetType().Name, name);
            }
        }

        private static void Write(object target, string name, object value)
        {
            var field = Find(target.GetType(), name) as FieldInfo ?? throw new MissingFieldException(target.GetType().Name, name);
            field.SetValue(target, value);
        }

        private static void Report(string what, string effect, Exception ex)
        {
            if (Reported.Add(what))
                Plugin.Log.Warn($"Can't use this game version's {what} (game {Application.version}), so {effect}: {ex}");
        }
    }
}
