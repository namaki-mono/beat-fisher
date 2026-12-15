using System.Collections.Generic;
using System.Linq;
using BeatFisher.Content;
using BeatFisher.Fish;
using Xunit;

namespace BeatFisher.Tests
{
    public class LadderTests
    {
        private static (Ladder ladder, List<string> errors) Parse(string overrideJson)
        {
            var errors = new List<string>();
            var ladder = Ladder.Parse(Ladder.EmbeddedJson(), overrideJson, errors);
            if (ladder != null) ContentValidator.CheckLadder(ladder, errors);
            return (ladder, errors);
        }

        [Fact]
        public void TheShippedLadderIsValid() => Assert.Empty(Parse(null).errors);

        [Fact]
        public void EveryLevelFrom2To23UnlocksSomething()
        {
            var levels = new HashSet<int>(Ladder.Current.Entries.Select(e => e.unlock.Level));
            foreach (int level in Enumerable.Range(2, 22)) Assert.Contains(level, levels);
        }

        [Fact]
        public void AnItemCanMoveLevels()
        {
            var (ladder, errors) = Parse("{ \"levels\": { \"3\": [], \"4\": [\"rod:bamboo\", \"bait:chill\", \"bait:steady\", \"bait:speed\"] } }");
            Assert.Empty(errors);
            Assert.Equal(4, ladder.For("rod:bamboo").Level);
        }

        [Fact]
        public void ARodCanUnlockFromAMilestone()
        {
            var (ladder, errors) = Parse("{ \"levels\": { \"3\": [] }, \"milestones\": { \"giant_fish\": [\"decor:plaque\", \"rod:bamboo\"] } }");
            Assert.Empty(errors);
            Assert.Same(Milestone.GiantFish, ladder.For("rod:bamboo").Milestone);
            Assert.Equal(0, ladder.For("rod:bamboo").Level);
        }

        [Theory]
        [InlineData("{ \"levels\": { \"3\": [\"rod:bambo\"] } }", "rod:bambo")]            // a typo: nothing by that name, and bamboo is now missing
        [InlineData("{ \"levels\": { \"3\": [] } }", "rod:bamboo")]                        // dropped: it could never unlock
        [InlineData("{ \"levels\": { \"4\": [\"rod:bamboo\"] } }", "listed twice")]       // moved without leaving its old level
        [InlineData("{ \"levels\": { \"one\": [] } }", "\"one\" isn't a level")]
        [InlineData("{ \"levels\": { \"1\": [] } }", "\"1\" isn't a level")]
        [InlineData("{ \"milestones\": { \"golden\": [] } }", "no milestone \"golden\"")]
        [InlineData("{ \"level\": {} }", "level")]
        [InlineData("{ \"levels\": ", "ladder.json")]
        public void MistakesGetClearErrors(string json, string mentions)
        {
            var errors = Parse(json).errors;
            Assert.NotEmpty(errors);
            Assert.Contains(mentions, string.Join(" ", errors));
        }
    }
}
