using Sidekick.Builds.Campaign;
using Xunit;

namespace Sidekick.Builds.Tests;

public class CampaignDataTests
{
    private static CampaignData Data => Fakes.Campaign;

    [Fact]
    public void RewardsPointToRealAreas()
    {
        Assert.Equal(Data.Rewards.Count, Data.Rewards.Select(x => x.Id).Distinct().Count());
        foreach (var reward in Data.Rewards)
        {
            Assert.NotEmpty(reward.AreaIds);
            foreach (var id in reward.AreaIds) Assert.NotNull(Data.FindArea(id));

            if (reward.Act == 0) continue;

            var area = Data.FindArea(reward.AreaIds[0])!;
            Assert.Equal(reward.AreaName, area.Name);
            Assert.Equal(reward.AreaLevel, area.Level);
            Assert.Equal(reward.Act, area.Act);
        }
    }

    [Fact]
    public void TotalsOfTheCampaignAreRight()
    {
        var rewards = Data.Rewards.Where(x => x.Act > 0).Select(x => x.GetValues(0)).ToList();

        Assert.Equal(24, rewards.Sum(x => x.WeaponSetPoints));
        Assert.Equal(100, rewards.Sum(x => x.Spirit));
        Assert.Equal(1, rewards.Sum(x => x.CharmSlots));
        Assert.Equal(8, Data.Trials.Sum(x => x.Points));
    }

    [Fact]
    public void EveryActHasFourWeaponSetPoints()
    {
        foreach (var act in Data.Acts) Assert.Equal(4, Data.Rewards.Where(x => x.Act == act.Number).Sum(x => x.Values.WeaponSetPoints));
    }

    [Fact]
    public void TextsAreShortEnoughForTheOverlay()
    {
        foreach (var reward in Data.Rewards)
        {
            Assert.InRange(reward.Task.Length, 5, 80);
            Assert.InRange(reward.Reward.Length, 3, 40);
        }
    }

    [Fact]
    public void ActsFollowEachOther()
    {
        for (var i = 1; i < Data.Acts.Count; i++) Assert.Equal(Data.Acts[i - 1].MaxLevel + 1, Data.Acts[i].MinLevel);
    }

    [Theory]
    [InlineData("g1_4", "The Grelwood")]
    [InlineData("G_Endgame_Town", "The Ziggurat Refuge")]
    public void AreasAreFoundByTheirId(string id, string name) => Assert.Equal(name, Data.FindArea(id)?.Name);

    [Fact]
    public void AreasAreFoundWithoutTheArticle() => Assert.Equal("G3_7", Data.FindAreaByName("Azak Bog")?.Id);
}
