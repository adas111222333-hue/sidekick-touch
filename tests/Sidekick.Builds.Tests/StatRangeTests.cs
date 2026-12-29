using Sidekick.Builds.Data;
using Xunit;

namespace Sidekick.Builds.Tests;

/// <summary>
/// Checks what items can have of a stat against values known from the game.
/// </summary>
public class StatRangeTests
{
    private const long PhysicalPercent = 1509134228;
    private const long AttackSkillLevels = 3035140377;

    private static BuildGameData Data => Fakes.GameData;

    [Theory]
    [InlineData("Boots", 2250533757, 40, 10, 25, 20, 15)]
    [InlineData("Boots", 2250533757, 72, 10, 35, 25, 20)]
    [InlineData("Amulets", 9187492, 72, 1, 3, 2, 1)]
    [InlineData("Rings", 3299347043, 72, 10, 139, 89, 49)]
    public void ValuesFitTheClassAndLevel(string itemClass, long stat, int level, double lowest, double highest, double good, double decent) =>
        Assert.Equal(new StatRange(lowest, highest, good, decent, false), Data.GetStatRange(itemClass, [stat], level));

    [Fact]
    public void ModsThatAddUpMakeTheHighestValueButNotTheUsualOne()
    {
        var range = Data.GetStatRange("Daggers", [PhysicalPercent], 72)!;

        // 179 of the normal mod and 79 of the one with accuracy.
        Assert.Equal(258, range.Highest);
        Assert.Equal(15, range.Lowest);
        Assert.Equal(144, range.Good);
        Assert.False(range.IsRare);
    }

    [Fact]
    public void ModsOfDifferentBasesDoNotAddUp()
    {
        // Pure armour boots have up to 190, and mixed ones less from a mod of their own.
        Assert.Equal(190, Data.GetStatRange("Boots", [3484657501], 72)?.Highest);
    }

    [Fact]
    public void DamageCountsAsItsAverage()
    {
        // Up to "Adds 39 to 66" at the highest tier.
        var range = Data.GetStatRange("Daggers", [1940865751], 72)!;

        Assert.Equal(52.5, range.Highest);
        Assert.InRange(range.Good, 15, 35);
    }

    [Theory]
    [InlineData(56, false)]
    [InlineData(57, true)]
    public void AModNeedsFourFifthsOfItsLevel(int level, bool canHave) => Assert.Equal(canHave, Data.GetStatRange("Daggers", [AttackSkillLevels], level) != null);

    [Fact]
    public void StatsOnlyFromEssencesAreRare()
    {
        var range = Data.GetStatRange("Daggers", [AttackSkillLevels], 90)!;

        Assert.True(range.IsRare);
        Assert.Equal(range.Highest, range.Good);
    }

    [Fact]
    public void StatsOfOddBasesAreRare() => Assert.True(Data.GetStatRange("Body Armours", [3917489142], 90)?.IsRare);

    [Fact]
    public void LessIsBelowZero()
    {
        var range = Data.GetStatRange("Boots", [3639275092], 72)!;

        Assert.Equal(-35, range.Lowest);
        Assert.Equal(-15, range.Highest);
        Assert.True(range.Good < range.Decent);
    }

    [Fact]
    public void OnlyTheStatThatTheClassHasCounts() =>
        Assert.Equal(Data.GetStatRange("Daggers", [210067635], 72), Data.GetStatRange("Daggers", [681332047, 210067635], 72));

    [Theory]
    [InlineData("Daggers", 2250533757)]
    [InlineData("Daggers", 681332047)]
    [InlineData("Nothing", 2250533757)]
    [InlineData(null, 2250533757)]
    public void WhatCannotBeHasNoRange(string? itemClass, long stat) => Assert.Null(Data.GetStatRange(itemClass, [stat], 90));

    [Fact]
    public void AllRangesAreInOrder()
    {
        foreach (var itemClass in new[] { "Daggers", "Wands", "Staves", "Rings", "Amulets", "Belts", "Helmets", "Body Armours", "Gloves", "Boots", "Quivers", "Foci" })
        {
            foreach (var stat in Data.GetRareStats(itemClass).Keys)
            {
                // Every mod can be worn from level 65 on.
                var range = Data.GetStatRange(itemClass, [stat], 66)!;

                Assert.InRange(range.Good, range.Lowest, range.Highest);
                Assert.InRange(range.Decent, range.Lowest, range.Highest);
                Assert.True(Math.Abs(range.Decent) <= Math.Abs(range.Good));
            }
        }
    }
}
