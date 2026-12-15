using System.Linq;
using BeatFisher.Fish;
using Xunit;

namespace BeatFisher.Tests
{
    /// <summary>What the level-up banner, "Next unlock" and every picker rely on.</summary>
    public class UnlockTests
    {
        [Theory]
        [InlineData(4, false)]
        [InlineData(5, true)]
        [InlineData(6, true)]
        public void ALevelUnlockIsMetFromThatLevel(int level, bool met) => Assert.Equal(met, new Unlock(5).IsMet(level, _ => false));

        [Fact]
        public void AMilestoneUnlockIgnoresLevel()
        {
            var unlock = new Unlock(Milestone.GiantFish);
            Assert.False(unlock.IsMet(99, _ => false));
            Assert.True(unlock.IsMet(1, m => m == Milestone.GiantFish));
            Assert.False(unlock.IsMet(1, m => m == Milestone.GoldenFish));
        }

        [Fact]
        public void StartersAreAlwaysMet() => Assert.True(Unlock.Starter.IsMet(1, _ => false));

        [Fact]
        public void LevelingUpListsWhatUnlocksInLadderOrder()
        {
            var unlocks = Unlockables.UnlocksBetween(3, 4).ToList();
            Assert.Equal(new[] { "Chill Worm", "Steady Worm", "Speedy Spinner" }, unlocks.Select(u => u.name));
            Assert.All(unlocks, u => Assert.Equal("bait", u.kind));
            Assert.All(unlocks, u => Assert.Equal(4, u.level));
        }

        [Fact]
        public void JumpingLevelsListsThemAllInOrder()
        {
            var levels = Unlockables.UnlocksBetween(1, 3).Select(u => u.level).ToList();
            Assert.Equal(new[] { 2, 2, 3 }, levels);
        }

        [Fact]
        public void TheFromLevelItselfIsNotListed() => Assert.DoesNotContain(Unlockables.UnlocksBetween(2, 3), u => u.level == 2);

        [Fact]
        public void StartersAndMilestoneRewardsNeverShowAsLevelUps()
        {
            var names = Unlockables.UnlocksBetween(1, int.MaxValue).Select(u => u.name).ToList();
            Assert.DoesNotContain("Twig Rod", names);
            Assert.DoesNotContain("Treasure Chest", names);
            Assert.DoesNotContain("Trophy Plaque", names);
        }

        [Fact]
        public void AfterTheLastLevelNothingIsLeft() => Assert.Empty(Unlockables.UnlocksBetween(23, int.MaxValue));

        [Fact]
        public void CosmeticKindsReadRight()
        {
            Assert.Equal("look", Unlockables.UnlocksBetween(5, 6).First().kind);
            Assert.Equal(new[] { "tackle box", "rod container" }, Unlockables.UnlocksBetween(17, 18).Select(u => u.kind));
            Assert.Equal("decoration", Unlockables.UnlocksBetween(18, 19).Single().kind);
        }

        [Fact]
        public void MilestonesListWhatTheyUnlock()
        {
            var unlock = Unlockables.UnlocksFor(Milestone.GoldenFish).Single();
            Assert.Equal("Treasure Chest", unlock.name);
            Assert.Equal("tackle box", unlock.kind);
            Assert.Equal("decoration", Unlockables.UnlocksFor(Milestone.Escapes).Single().kind);
        }
    }
}
