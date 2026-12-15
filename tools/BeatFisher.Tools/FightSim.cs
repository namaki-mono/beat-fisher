using System;
using System.Collections.Generic;
using BeatFisher.Data;
using BeatFisher.Fish;
using BeatFisher.Minigame;
using BeatFisher.Minigame.Traits;

namespace BeatFisher.Tools
{
    /// <summary>
    /// Sloppy player bots (reaction lag, noise, lapses) fight each rod in the game's own table, with the Twig Rod as the
    /// baseline. XP per minute = catches × rod weight × perfect payout ÷ (fight time + bite wait + 6 s to cast and reel).
    /// Bots play tighter than people, so compare rods against each other rather than reading absolute numbers.
    /// Not modeled: the Lucky Rod's extra trait rolls (its fights are plain ones here, so it reads low).
    /// </summary>
    internal static class FightSim
    {
        private const float Dt = 1f / 60f;
        private const float MaxFightSeconds = 120f;
        private const int ReactionLagTicks = 15;
        private const float AverageBiteWait = 10f;
        private const float CastAndReelSeconds = 6f;
        private const double TraitShare = 0.2;

        private static readonly FishTrait[] FightTraits = { FishTrait.Teleporting, FishTrait.Dancer, FishTrait.Chonky, FishTrait.Chameleon };

        public static void Run(int fights, int seed)
        {
            var rng = new Random(seed);
            var motions = (FishMotion[])Enum.GetValues(typeof(FishMotion));
            foreach (var difficulty in new[] { CatchDifficulty.Normal, CatchDifficulty.Hard })
            {
                Console.WriteLine($"== {difficulty}: catch %, average fight, perfect %, XP/min vs the Twig Rod (trigger | tilt)");
                var baseline = new float[2];
                foreach (var rod in RodType.All)
                {
                    string line = $"  {rod.Name,-14}";
                    int m = 0;
                    foreach (var mode in new[] { BarControlMode.Acceleration, BarControlMode.Velocity })
                    {
                        int caught = 0, perfect = 0, snaps = 0;
                        float fightTime = 0f, caughtTime = 0f, payout = 0f;
                        for (int i = 0; i < fights; i++)
                        {
                            var fish = new FishProfile
                            {
                                Difficulty = 0.15f + (float)rng.NextDouble() * 0.8f,
                                Motion = motions[rng.Next(motions.Length)],
                                WeightKg = 3f,
                                Trait = rng.NextDouble() < TraitShare ? FightTraits[rng.Next(FightTraits.Length)] : FishTrait.None,
                            };
                            var result = Fight(fish, difficulty, mode, rod, rng);
                            fightTime += result.seconds;
                            if (result.snapped) snaps++;
                            if (!result.caught) continue;
                            caught++;
                            caughtTime += result.seconds;
                            if (result.perfect) perfect++;
                            float perfectPay = rod.PerfectMultiplier ?? XpRules.PerfectMultiplier;
                            payout += rod.WeightMultiplier * (result.perfect ? perfectPay : 1f);
                        }
                        float minutes = (fightTime + fights * (AverageBiteWait * rod.WaitTime + CastAndReelSeconds)) / 60f;
                        float rate = payout / minutes;
                        if (rod == RodType.Starter) baseline[m] = rate;
                        line += $"  {100f * caught / fights,5:F1}% {caughtTime / Math.Max(1, caught),4:F1}s pf {100f * perfect / fights,3:F0}% xp/min {rate / baseline[m],4:F2}" +
                            $"{(snaps > 0 ? $" snap {100f * snaps / fights:F0}%" : "")} |";
                        m++;
                    }
                    Console.WriteLine(line);
                }
            }
        }

        private static (bool caught, bool perfect, bool snapped, float seconds) Fight(FishProfile fish, CatchDifficulty difficulty, BarControlMode mode, RodType rod, Random rng)
        {
            var game = new CatchMinigame(fish, CatchTuning.For(difficulty), rod.FightLength, rng, rod.ZoneSpeed, rod.ZoneSize, rod.BarPerks);
            var seenHistory = new Queue<float>();
            float time = 0f, inZone = 0f, lapse = 0f, noise = 0f, lastSeen = game.FishPosition, anticipate = 0f, anticipateTarget = 0f;
            bool chameleon = fish.Trait == FishTrait.Chameleon;
            while (game.Result == CatchResult.Ongoing && time < MaxFightSeconds)
            {
                bool visible = !chameleon || game.FishInZone || time % 2.4f < 0.3f;
                seenHistory.Enqueue(visible ? game.FishPosition : float.NaN);
                float seen = seenHistory.Count > ReactionLagTicks ? seenHistory.Dequeue() : seenHistory.Peek();
                if (float.IsNaN(seen)) seen = lastSeen; else lastSeen = seen;
                if (game.TraitFight is TeleportingFight blink && blink.BlinkWarning > 0.4f) seen = blink.BlinkTarget;
                int danced = (game.TraitFight as DancerFight)?.Danced ?? 0;
                if (danced != 0 && rng.NextDouble() < 0.7)
                {
                    anticipate = 0.2f;
                    anticipateTarget = Math.Clamp(game.FishPosition + danced * 0.47f, 0f, 1f);
                }
                if (anticipate > 0f)
                {
                    seen = anticipateTarget;
                    anticipate -= Dt;
                }
                if (rng.NextDouble() < 0.4 * Dt) lapse = 0.3f + (float)rng.NextDouble() * 0.4f;
                noise += (((float)rng.NextDouble() * 2f - 1f) * 0.6f - noise) * Dt * 2f;
                float error = seen + noise * 0.15f - (game.ZonePosition + game.ZoneSize / 2f);
                float control = mode == BarControlMode.Acceleration
                    ? lapse > 0f ? (rng.NextDouble() < 0.5 ? 1f : 0f) : (error > -0.03f ? 1f : 0f)
                    : lapse > 0f ? 0f : Math.Clamp(error * 5f + 0.07f, -1f, 1f);
                lapse -= Dt;
                game.Tick(Dt, control, mode);
                if (game.FishInZone) inZone += Dt;
                time += Dt;
            }
            return (game.Result == CatchResult.Caught, time > 0f && inZone / time >= XpRules.PerfectZoneShare, game.EndedBy != null, time);
        }
    }
}
