using System;
using System.Text;
using BeatFisher.Fish;
using BeatFisher.Minigame;
using BeatFisher.Minigame.Perks;
using BeatFisher.Minigame.Traits;
using Xunit;

namespace BeatFisher.Tests
{
    /// <summary>
    /// Seeded fights across every difficulty, input mode, fight perk and trait. Each fight's line carries a checksum of
    /// everything the catch bar reads on every tick, so changing any fight number or rule shows up here.
    /// </summary>
    public class FightTraceTests
    {
        private const float Dt = 1f / 60f;
        private const int MaxTicks = 7200;

        [Fact]
        public void FightsMatchBaseline()
        {
            var sb = new StringBuilder();
            var traits = (FishTrait[])Enum.GetValues(typeof(FishTrait));
            var motions = (FishMotion[])Enum.GetValues(typeof(FishMotion));
            int seed = 1;
            foreach (CatchDifficulty difficulty in Enum.GetValues(typeof(CatchDifficulty)))
            foreach (BarControlMode mode in Enum.GetValues(typeof(BarControlMode)))
            foreach (var (name, perk) in new (string, BarPerk)[] { ("None", null), ("Combo", new ComboPerk()), ("Magnet", new MagnetPerk()), ("Glass", new GlassPerk()) })
            foreach (var trait in traits)
            {
                var motion = motions[seed % motions.Length];
                var fish = new FishProfile { Difficulty = 0.1f + 0.85f * (seed % 7) / 6f, Motion = motion, WeightKg = 3f, Trait = trait, ZoneScale = seed % 3 == 0 ? 0.86f : 1f };
                sb.Append($"{difficulty} {mode} {name} {trait} {motion} d={Golden.F(fish.Difficulty)}: {Fight(fish, difficulty, mode, perk, seed)}\n");
                seed++;
            }
            Golden.Check("fights", sb.ToString());
        }

        private static string Fight(FishProfile fish, CatchDifficulty difficulty, BarControlMode mode, BarPerk perk, int seed)
        {
            var game = new CatchMinigame(fish, CatchTuning.For(difficulty), 1f, new Random(seed), 1f, 1f, perk == null ? null : new[] { perk });
            var bot = new Random(seed + 1000);
            uint hash = 2166136261;
            int ticks = 0;
            while (game.Result == CatchResult.Ongoing && ticks < MaxTicks)
            {
                float error = game.FishPosition + ((float)bot.NextDouble() - 0.5f) * 0.3f - (game.ZonePosition + game.ZoneSize / 2f);
                float control = mode == BarControlMode.Acceleration
                    ? (error > -0.03f ? 1f : 0f)
                    : Math.Clamp(error * 5f + 0.07f, -1f, 1f);
                game.Tick(Dt, control, mode);
                ticks++;
                foreach (float v in new[]
                {
                    game.ZonePosition, game.FishPosition, game.Progress, game.FishAgitation, (game.TraitFight as TeleportingFight)?.BlinkWarning ?? 0f, game.ZoneStunned,
                    (game.TraitFight as ChonkyFight)?.Dazed ?? 0f, perk is ComboPerk ? game.PerkLevel(perk) : 0f, perk is GlassPerk ? game.PerkLevel(perk) : 0f, (game.TraitFight as DancerFight)?.ShowProgress ?? 0f, (game.TraitFight as ChonkyFight)?.ChargeCueProgress ?? 0f, (game.TraitFight as DancerFight)?.Danced ?? 0, (game.TraitFight as ChonkyFight)?.ChargeCue ?? 0,
                })
                    hash = Mix(hash, BitConverter.SingleToUInt32Bits(v));
            }
            return $"{game.Result}{(game.EndedBy != null ? " snapped" : "")} ticks={ticks} zone={Golden.F(game.ZoneSize)} progress={Golden.F(game.Progress)} hash={hash:X8}";
        }

        private static uint Mix(uint hash, uint value)
        {
            for (int i = 0; i < 4; i++)
            {
                hash = (hash ^ (value & 0xFF)) * 16777619;
                value >>= 8;
            }
            return hash;
        }
    }
}
