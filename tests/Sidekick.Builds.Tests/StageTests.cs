using Sidekick.Builds.Guides;
using Sidekick.Builds.Import;
using Xunit;

namespace Sidekick.Builds.Tests;

public class StageTests
{
    private static IReadOnlyList<BuildStage> Assign(params string[] names) => new GuideFinisher(Fakes.GameData, Fakes.Campaign).WithLevels(names.Select((x, i) => new BuildStage
    {
        Id = i.ToString(),
        Name = x,
    }).ToList());

    [Theory]
    [InlineData("Level 1 - 40", 1, 40)]
    [InlineData("Level 1-5", 1, 5)]
    [InlineData("Lvl 23–45 (campaign)", 23, 45)]
    [InlineData("Level 44+", 44, 100)]
    [InlineData("70+", 70, 100)]
    [InlineData("Leveling (1-30)", 1, 30)]
    [InlineData("Until level 30", 1, 30)]
    [InlineData("Early Maps", null, null)]
    [InlineData("Endgame 2 Exalted", null, null)]
    public void LevelsAreReadFromNames(string name, int? min, int? max)
    {
        var parsed = StageName.Parse(name);

        Assert.Equal((min, max), (parsed.MinLevel, parsed.MaxLevel));
    }

    [Theory]
    [InlineData("Act 1", 1, 1)]
    [InlineData("Acts 1-3", 1, 3)]
    [InlineData("Act 2 to Act 4", 2, 4)]
    [InlineData("ACT III", 3, 3)]
    [InlineData("Act 4 & 5", 4, 5)]
    [InlineData("Act 4 - Endgame", 4, 6)]
    public void ActsAreReadFromNames(string name, int min, int max)
    {
        var parsed = StageName.Parse(name);

        Assert.Equal((min, max), (parsed.MinAct, parsed.MaxAct));
    }

    [Fact]
    public void ActsGetTheirLevels()
    {
        var stages = Assign("Act 1", "Act 2-3", "Act 4+");

        Assert.Equal(["1-15", "16-45", "46-100"], stages.Select(x => $"{x.MinLevel}-{x.MaxLevel}"));
        Assert.True(stages.All(x => !x.LevelsAreGuessed));
    }

    [Fact]
    public void StagesOfRealGuidesHaveNoGaps()
    {
        var stages = Assign("Level 1-5", "Level 5-21", "Level 22-30", "Level 30-44", "Level 44+");

        Assert.Equal(["1-4", "5-21", "22-29", "30-43", "44-100"], stages.Select(x => $"{x.MinLevel}-{x.MaxLevel}"));
    }

    [Fact]
    public void TheEndgameIsSortedBehindTheCampaign()
    {
        var stages = Assign("Endgame", "Leveling", "Early Endgame", "Mirror Tier");

        Assert.Equal(["Leveling", "Early Endgame", "Endgame", "Mirror Tier"], stages.Select(x => x.Name));
        Assert.Equal([1, 65, 75, 95], stages.Select(x => x.MinLevel));
    }

    [Fact]
    public void NamesWithoutAMeaningKeepTheirPlace()
    {
        var stages = Assign("Level 1-30", "Sword version", "Spear version", "Endgame");

        Assert.Equal(["Level 1-30", "Sword version", "Spear version", "Endgame"], stages.Select(x => x.Name));
        Assert.Equal([1, 31, 31, 75], stages.Select(x => x.MinLevel));
    }

    [Fact]
    public void OtherWaysToPlayAreNotSteps()
    {
        var stages = Assign("Rage Stacker", "Earthquake Alt", "Sunder Alt");

        Assert.Equal(["Rage Stacker", "Earthquake Alt", "Sunder Alt"], stages.Select(x => x.Name));
        Assert.All(stages, x => Assert.Equal((1, 100), (x.MinLevel, x.MaxLevel)));
    }

    [Fact]
    public void NumberedStepsFollowEachOther()
    {
        var stages = Assign("Step 1", "Step 2", "Step 3");

        Assert.Equal([1, 11, 21], stages.Select(x => x.MinLevel));
        Assert.Equal(100, stages[2].MaxLevel);
    }

    [Fact]
    public void ASingleStageLastsForever()
    {
        var stage = Assert.Single(Assign("Endgame"));

        Assert.Equal((1, 100), (stage.MinLevel, stage.MaxLevel));
    }
}
