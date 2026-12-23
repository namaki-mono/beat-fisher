using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BeatFisher.Fish;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

#pragma warning disable CS0649 // the tuning classes are filled in from JSON
namespace BeatFisher.Content
{
    /// <summary>
    /// The balance numbers, from Content/balance.json (see the comments there for what each one does). Read them through
    /// <see cref="Current"/> at the moment they're used, so a reload applies straight away. Unity-free so tests and sims load the same file.
    /// </summary>
    internal sealed class Tuning
    {
        private const string Resource = "BeatFisher.Content.balance.json";
        public const int RatingCount = 7;

        private static Tuning _current;

        /// <summary>The numbers in force. Loads the embedded file on first use: the tests guarantee it's valid.</summary>
        public static Tuning Current => _current ?? (_current = LoadEmbedded());

        public int SchemaVersion;
        public ProgressionTuning Progression;
        public DifficultyTable Difficulty;
        public RodStatTables RodStats;
        public FishWeightTuning FishWeight;
        public FishProfileTuning FishProfile;
        public TraitTuning Traits;
        public BiteTuning Bites;
        public CastingSpotTuning CastingSpot;
        public FightTuning Fight;
        public CastingTuning Casting;

        /// <summary>Puts already checked numbers in force.</summary>
        public static void Apply(Tuning tuning) => _current = tuning;

        /// <summary>Puts the embedded file back in force.</summary>
        public static void ResetToEmbedded() => _current = LoadEmbedded();

        /// <summary>
        /// Puts the embedded numbers in force with <paramref name="overrideJson"/> merged over them. On any error nothing
        /// changes and the errors say what's wrong.
        /// </summary>
        public static bool TryApplyOverride(string overrideJson, out List<string> errors)
        {
            var tuning = Parse(EmbeddedJson(), overrideJson, out errors);
            if (tuning == null) return false;
            _current = tuning;
            return true;
        }

        private static Tuning LoadEmbedded()
        {
            var tuning = Parse(EmbeddedJson(), null, out var errors);
            if (tuning == null) throw new InvalidOperationException("The embedded balance.json is invalid: " + string.Join("; ", errors));
            return tuning;
        }

        internal static string EmbeddedJson()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }

        /// <summary>Strict on purpose: a misspelled name or a missing value is an error, never a quiet default.</summary>
        internal static Tuning Parse(string json, string overrideJson, out List<string> errors)
        {
            var found = errors = new List<string>();
            try
            {
                var merged = JObject.Parse(json);
                if (overrideJson != null)
                    merged.Merge(JObject.Parse(overrideJson), new JsonMergeSettings { MergeArrayHandling = MergeArrayHandling.Replace });
                var tuning = merged.ToObject<Tuning>(JsonSerializer.Create(new JsonSerializerSettings
                {
                    ContractResolver = new RequireEverything(),
                    MissingMemberHandling = MissingMemberHandling.Error,
                    Error = (_, args) =>
                    {
                        found.Add(args.ErrorContext.Error.Message);
                        args.ErrorContext.Handled = true;
                    },
                }));
                if (found.Count == 0) Validate(tuning, found);
                return found.Count == 0 ? tuning : null;
            }
            catch (JsonException ex)
            {
                found.Add(ex.Message);
                return null;
            }
        }

        private static void Validate(Tuning t, List<string> errors)
        {
            void Table(string name, float[] table)
            {
                if (table.Length != RatingCount) errors.Add($"rodStats.{name} needs {RatingCount} values, one per rating from -3 to +3; it has {table.Length}.");
            }
            void Chance(string name, double value)
            {
                if (value < 0.0 || value > 1.0) errors.Add($"{name} is a chance, so it must be from 0 to 1; it is {value}.");
            }
            void Positive(string name, double value)
            {
                if (value <= 0.0) errors.Add($"{name} must be above 0; it is {value}.");
            }
            void Ordered(string name, double min, double max)
            {
                if (min > max) errors.Add($"{name}: the low value ({min}) is above the high one ({max}).");
            }

            Table("handling", t.RodStats.Handling);
            Table("catchZone", t.RodStats.CatchZone);
            Table("reelSpeed", t.RodStats.ReelSpeed);
            Table("biteSpeed", t.RodStats.BiteSpeed);

            Chance("fishWeight.giantChance", t.FishWeight.GiantChance);
            Chance("traits.goldenChance", t.Traits.GoldenChance);
            Chance("traits.traitChance", t.Traits.TraitChance);
            Chance("traits.favoriteShare", t.Traits.FavoriteShare);
            Chance("fight.chainBlinkChance", t.Fight.ChainBlinkChance);
            Chance("progression.perfectZoneShare", t.Progression.PerfectZoneShare);

            Positive("progression.xpPerLevelBase", t.Progression.XpPerLevelBase);
            Positive("progression.catchXpKgDivisor", t.Progression.CatchXpKgDivisor);
            Positive("fight.gainRate", t.Fight.GainRate);
            Positive("fight.dashTime", t.Fight.DashTime);
            Positive("fight.dazeTime", t.Fight.DazeTime);
            Positive("fight.chargeWindup", t.Fight.ChargeWindup);
            Positive("fight.blinkWarnTime", t.Fight.BlinkWarnTime);
            Positive("traits.chonkyWeight", t.Traits.ChonkyWeight);
            foreach (var trait in FishTraits.All)
                if (trait != FishTrait.None && !t.Traits.Xp.ContainsKey(FishTraits.XpKey(trait)))
                    errors.Add($"traits.xp has no value for {FishTraits.XpKey(trait)}.");
            foreach (string key in t.Traits.Xp.Keys)
                if (!FishTraits.All.Any(trait => trait != FishTrait.None && FishTraits.XpKey(trait) == key))
                    errors.Add($"traits.xp has \"{key}\", but there is no such trait.");
            Positive("fishProfile.zoneChangeRange", t.FishProfile.ZoneChangeRange);

            Ordered("fishProfile.npsEasiest / npsHardest", t.FishProfile.NpsEasiest, t.FishProfile.NpsHardest);
            Ordered("fishProfile.shortestSeconds / longestSeconds", t.FishProfile.ShortestSeconds, t.FishProfile.LongestSeconds);
            Ordered("fishWeight.normalMin / normalMax", t.FishWeight.NormalMin, t.FishWeight.NormalMax);
            Ordered("fishWeight.giantMin / giantMax", t.FishWeight.GiantMin, t.FishWeight.GiantMax);
            Ordered("bites.minWait / maxWait", t.Bites.MinWait, t.Bites.MaxWait);
            Ordered("fight.minZoneSize / maxZoneSize", t.Fight.MinZoneSize, t.Fight.MaxZoneSize);
            Ordered("casting.minSpeed / maxSwingSpeed", t.Casting.MinSpeed, t.Casting.MaxSwingSpeed);
            Ordered("casting.minSpeed / desktopMaxSpeed", t.Casting.MinSpeed, t.Casting.DesktopMaxSpeed);
            Positive("casting.gravity", t.Casting.Gravity);
            Ordered("casting.minPitch / maxPitch", t.Casting.MinPitch, t.Casting.MaxPitch);
            if (t.Fight.MaxZoneSize > 1f) errors.Add($"fight.maxZoneSize can't be more than the whole bar (1); it is {t.Fight.MaxZoneSize}.");
        }

        private sealed class RequireEverything : CamelCasePropertyNamesContractResolver
        {
            protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
            {
                var property = base.CreateProperty(member, memberSerialization);
                property.Required = Required.Always;
                return property;
            }
        }
    }

    internal sealed class ProgressionTuning
    {
        public int XpPerLevelBase, XpPerLevelStep;
        public float CatchXpBase, CatchXpLinear, CatchXpCubic, CatchXpKgDivisor, CatchXpMinKg;
        public float PerfectZoneShare, PerfectMultiplier;
        public int EscapeXp;
        public float OwnedMapXpShare;
        public float ClearXpBase, ClearXpMaxNps, FullComboMultiplier;
    }

    internal sealed class DifficultyTable
    {
        public DifficultyTuning Easy, Normal, Hard, Expert;
    }

    internal sealed class DifficultyTuning
    {
        public float FishScale, ZoneSize, LossScale, WeightScale;
    }

    internal sealed class RodStatTables
    {
        public float[] Handling, CatchZone, ReelSpeed, BiteSpeed;
    }

    internal sealed class FishWeightTuning
    {
        public float MinKg, KgPerMinute, KgPerNote, KgPerMinuteNoNotes, MaxSeconds, MaxNps;
        public double GiantChance;
        public float GiantMin, GiantMax, NormalMin, NormalMax;
    }

    internal sealed class FishProfileTuning
    {
        public float NpsEasiest, NpsHardest, NpsShare, ExpertPlusBonus, ShortestSeconds, LongestSeconds, LengthShare, MinDifficulty;
        public float NeutralNjs, MaxZoneChange, ZoneChangeRange, ZoneChangePower;
        public float SlowBpm, FastBpm;
    }

    internal sealed class TraitTuning
    {
        public double GoldenChance, TraitChance, FavoriteShare;
        public float ChonkyWeight;
        /// <summary>XP multiplier by lowercase trait name; the checks make sure every trait has one.</summary>
        public Dictionary<string, float> Xp;
    }


    internal sealed class BiteTuning
    {
        public float MinWait, MaxWait;
        public int MaxNibbles;
        public float NibbleMinSpacing, FirstNibbleAfter, LastNibbleBefore, BiteWindow, NibbleWindow;
    }

    internal sealed class CastingSpotTuning
    {
        public float WeightRange, WeightNoise, FightRange, FightNoise;
    }

    internal sealed class FightTuning
    {
        public float StartProgress, GainRate, LossRate, MinZoneSize, MaxZoneSize;
        public float TriggerAcceleration, TriggerGravity, MaxZoneSpeed, BottomBounce, TiltMaxSpeed, TiltResponsiveness, TiltSag;
        public float RetargetBase, RetargetPerDifficulty, SmoothRetargetShare, ReachBase, ReachPerDifficulty;
        public float DartChancePerDifficulty, DartCooldown, DartBurst, SmoothSpeedShare;
        public float StiffnessBase, StiffnessPerDifficulty, DampingBase, DampingPerCalm;
        public float BlinkDelayBase, BlinkDelayPerDifficulty, BlinkDelaySpread, BlinkWarnTime, BlinkMinJump, BlinkGrace;
        public double ChainBlinkChance;
        public float ChainBlinkDelay;
        public float DanceRestBase, DanceRestPerDifficulty, DanceRestSpread, DanceShowBase, DanceShowPerNote, DanceHideTime, DashTime, DashHold, DashGrace;
        public float ChargeDelayMin, ChargeDelaySpread, ChargeWindup, ChargeSpeed, ChonkyGain, ChonkySag, ChonkyGravity, SlamSpeed, BonkCooldown, DazeTime;
    }

    internal sealed class CastingTuning
    {
        public float SwingWindow, SwingSpan, MinSpeed, MaxSwingSpeed, Lift, MinPitch, MaxPitch, DesktopPitch, DesktopMaxSpeed, Gravity, AirDrag;
    }
}
