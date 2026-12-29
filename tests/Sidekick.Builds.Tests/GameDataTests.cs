using Sidekick.Builds.Data;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

/// <summary>
/// Checks that the generated data still fits together. Run them after making the data for a new version of the game.
/// </summary>
public class GameDataTests
{
    private static BuildGameData Data => Fakes.GameData;

    [Theory]
    [InlineData("Metadata/Items/Gem/SkillGemArchmage", "Archmage")]
    [InlineData("Metadata/Items/Gems/SkillGemArchmage", "Archmage")]
    [InlineData("Contagion", "Contagion")]
    [InlineData("contagionplayer", "Contagion")]
    [InlineData("supportunleashplayer", "Unleash")]
    [InlineData("Rapid Attacks", "Rapid Attacks I")]
    [InlineData("rapid attacks 2", "Rapid Attacks II")]
    [InlineData("herald-of-ice", "Herald of Ice")]
    public void GemsAreFoundByAllTheirNames(string text, string name) => Assert.Equal(name, Data.FindGem(text)?.Name);

    [Theory]
    [InlineData("Contagion", GemKind.Active, UncutGemKind.Skill, 1)]
    [InlineData("Herald of Ice", GemKind.Spirit, UncutGemKind.Spirit, 4)]
    [InlineData("Skeletal Sniper", GemKind.Spirit, UncutGemKind.Skill, 1)]
    [InlineData("Cast on Critical", GemKind.Meta, UncutGemKind.Spirit, 14)]
    [InlineData("Rapid Attacks II", GemKind.Support, UncutGemKind.Support, 4)]
    [InlineData("Mace Strike", GemKind.Granted, UncutGemKind.None, 0)]
    public void GemsHaveTheirKindAndUncutGem(string name, GemKind kind, UncutGemKind uncut, int level)
    {
        var gem = Data.FindGem(name);

        Assert.Equal(kind, gem?.Kind);
        Assert.Equal(uncut, gem?.UncutGem);
        Assert.Equal(level, gem?.UncutLevel);
    }

    [Fact]
    public void GemLevelsFollowTheCharacterLevel()
    {
        var herald = Data.FindGem("Herald of Ice")!;

        Assert.Equal(10, Data.GetFirstLevel(herald));
        Assert.Equal(0, Data.GetUsableGemLevel(herald, 9));
        Assert.Equal(4, Data.GetUsableGemLevel(herald, 13));
        Assert.Equal(5, Data.GetUsableGemLevel(herald, 14));
        Assert.Equal(20, Data.GetUsableGemLevel(herald, 100));
        Assert.Equal(30, herald.GetSpirit(5));
    }

    [Fact]
    public void AttributeNeedsGrowWithTheGemLevel()
    {
        var gem = Data.FindGem("Contagion")!;

        Assert.Equal(new AttributeValues(0, 0, 0), Data.GetAttributeRequirement(gem, 1));
        Assert.Equal(new AttributeValues(0, 0, 157), Data.GetAttributeRequirement(gem, 20));
    }

    [Fact]
    public void EverySupportGemAddsFiveOfItsAttribute()
    {
        var supports = new[] { "Rapid Attacks I", "Rapid Attacks II", "Unleash" }.Select(x => Data.FindGem(x)!);

        Assert.Equal(new AttributeValues(0, 10, 5), Data.GetSupportRequirement(supports));
    }

    [Fact]
    public void ConnectionsOfPassivesGoBothWays()
    {
        foreach (var node in Data.Passives.Values)
        {
            foreach (var other in node.Connections) Assert.Contains(node.Id, Data.Passives[other].Connections);
        }
    }

    [Fact]
    public void EveryClassAndAscendancyHasAStart()
    {
        Assert.Equal(10, Data.Classes.Count);
        foreach (var item in Data.Classes)
        {
            Assert.Equal(PassiveKind.ClassStart, Data.FindPassive(item.StartNodeId)?.Kind);
            Assert.NotEmpty(item.Ascendancies);
            foreach (var ascendancy in item.Ascendancies) Assert.Equal(PassiveKind.AscendancyStart, Data.FindPassive(ascendancy.StartNodeId)?.Kind);
        }
    }

    [Theory]
    [InlineData("node-59779")]
    [InlineData("59779")]
    [InlineData("armour_and_evasion2")]
    public void PassivesAreFoundByAllTheirIds(string id) => Assert.Equal(59779, Data.FindPassive(id)?.Id);

    [Theory]
    [InlineData("Lich", "Witch")]
    [InlineData("Witch3", "Witch")]
    [InlineData("Chevalier", "Duelist")]
    public void AscendanciesAreFoundInEveryLanguage(string name, string className) => Assert.Equal(className, Data.FindAscendancy(name)?.ClassName);

    [Theory]
    [InlineData("Withered Wand", "Withered Wand", "Wands")]
    [InlineData("Stout Withered Wand of Skill", "Withered Wand", "Wands")]
    [InlineData("Mail Coat", "Belted Coat", "Body Armours")]
    public void BasesAreFoundInItemNames(string text, string name, string itemClass)
    {
        Assert.Equal(name, Data.FindBase(text)?.Name);
        Assert.Equal(itemClass, Data.FindBase(text)?.ItemClass);
    }

    [Fact]
    public void UniquesKnowTheirBase() => Assert.Equal("Rings", Data.FindUnique("blackheart")?.ItemClass);

    [Fact]
    public void RunesAreFoundByTheirShortForm() => Assert.Equal("Lesser Vision Rune", Data.FindRuneName("soulcore-runeaccuracylesser"));

    [Fact]
    public void PassivesAreOrderedAlongTheirConnections()
    {
        var order = PassiveRoute.Order(Data, [44605, 13081, 56910, 14254, 97, 34061, 52442, 59779], [50986], []);

        var reached = new HashSet<int>
        {
            50986,
        };
        foreach (var id in order)
        {
            Assert.Contains(Data.FindPassive(id)!.Connections, reached.Contains);
            reached.Add(id);
        }

        Assert.Equal(8, order.Count);
    }

    [Fact]
    public void PassiveGoalsComeInTheAuthorsOrder()
    {
        var order = PassiveRoute.Order(Data, [44605, 13081, 56910, 14254, 97, 34061, 52442, 59779], [50986], [56910, 44605]);

        Assert.Equal([59779, 97, 52442, 34061, 56910, 14254, 13081, 44605], order);
    }

    [Theory]
    [InlineData("Daggers", 2375316951, 587431675)]
    [InlineData("Daggers", 210067635, 681332047)]
    [InlineData("Daggers", 2694482655, 3556824919)]
    [InlineData("Amulets", 587431675, 2375316951)]
    [InlineData("Gloves", 681332047, 210067635)]
    [InlineData("Quivers", 2194114101, 587431675)]
    public void EachClassHasOnlyItsOwnOfTheStatsThatReadTheSame(string itemClass, long own, long other)
    {
        var stats = Data.GetRareStats(itemClass);

        Assert.True(stats.ContainsKey(own));
        Assert.False(stats.ContainsKey(other));
    }

    [Theory]
    [InlineData("Midnight Dirk", 72, "Obsidian Dagger")]
    [InlineData("Midnight Dirk", 74, "Midnight Dirk")]
    [InlineData("Midnight Dirk", 20, null)]
    public void BeforeTheLevelOfABaseASmallerOneWithTheSameStatIsFound(string name, int level, string? expected) => Assert.Equal(expected, Data.FindWearableBase(name, level)?.Name);
}
