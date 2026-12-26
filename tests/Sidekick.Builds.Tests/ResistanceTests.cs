using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

public class ResistanceTests
{
    private static readonly ItemAdvisor Items = new(Fakes.GameData);

    private static string Ring(params string[] stats) => $"""
        Item Class: Rings
        Rarity: Rare
        Test Loop
        Iron Ring
        --------
        Item Level: 60
        --------
        {string.Join("\n", stats)}
        """;

    private static CharacterState Character(string first, params (GearSlot Slot, string Text)[] more)
    {
        var equipment = new[] { GearSlot.Ring2, GearSlot.Amulet, GearSlot.Belt, GearSlot.Gloves }.ToDictionary(x => x, _ => Ring("+20% to all Elemental Resistances"));
        equipment[GearSlot.Ring1] = first;
        foreach (var (slot, text) in more) equipment[slot] = text;
        return Sample.Character(70) with { Equipment = equipment };
    }

    [Fact]
    public void TheWornItemIsTakenOffFirst()
    {
        var advice = Sample.GetAdvice(Character(Ring("+30% to Fire Resistance")));
        var swap = ResistanceSwap.Create(advice, GearSlot.Ring1)!;

        var after = swap.With(Items.Parse(Ring("+25% to Cold Resistance", "+10% to Chaos Resistance")));

        Assert.Equal(advice.Resistances.Fire - 30, after.Fire);
        Assert.Equal(advice.Resistances.Cold + 25, after.Cold);
        Assert.Equal(advice.Resistances.Lightning, after.Lightning);
        Assert.Equal(advice.Resistances.Chaos + 10, after.Chaos);
    }

    [Fact]
    public void MoreThanTheLimitIsWorthNothing()
    {
        var swap = new ResistanceSwap(new(75, 70, 90, 0), new(75, 60, 50, -10), 75);
        var useful = swap.GetUseful(Items.Parse(Ring("+30% to all Elemental Resistances", "+20% to Chaos Resistance")));

        Assert.Equal(new ResistanceValues(0, 15, 25, 20), useful);
        Assert.Equal(new ResistanceValues(0, 15, 25, 85), swap.Missing);
    }

    [Fact]
    public void OnlyAResistanceBelowTheLimitIsALoss()
    {
        var swap = new ResistanceSwap(new(100, 75, 40, 0), new(80, 60, 40, 0), 75);

        Assert.True(swap.IsLosing(Items.Parse(Ring("+10% to Cold Resistance"))));
        Assert.False(swap.IsLosing(Items.Parse(Ring("+15% to Cold Resistance"))));
        Assert.Equal(new ResistanceValues(0, 5, 0, 0), swap.GetLoss(Items.Parse(Ring("+10% to Cold Resistance"))));
    }

    [Fact]
    public void TheSecondWeaponSetHasItsOwnResistances()
    {
        var advice = Sample.GetAdvice(Character(Ring("+30% to Fire Resistance"), (GearSlot.Offhand2, Ring("+12% to Fire Resistance"))));

        Assert.Equal(advice.Resistances.WithSet1.Fire + 12, advice.Resistances.WithSet2.Fire);
        Assert.Equal(advice.Resistances.WithSet1.Fire, ResistanceSwap.Create(advice, GearSlot.Offhand2)!.Without.Fire);
    }

    [Fact]
    public void WithoutGearNothingIsSaid()
    {
        Assert.Null(ResistanceSwap.Create(Sample.GetAdvice(Sample.Character(70)), GearSlot.Ring1));
    }

    [Fact]
    public void PassivesOutsideOfTheGuideCount()
    {
        var node = Sample.GameData.Passives.Values.First(x => x is { IsAscendancy: false, CostsPoint: true } && x.Stats.Any(stat => stat.StartsWith('+') && stat.EndsWith("% to Fire Resistance")) && !Sample.Nearest.Contains(x.Id));
        var character = Character(Ring("+30% to Fire Resistance")) with { PassivesAreComplete = true, Passives = new Dictionary<int, int> { [Sample.Nearest[0]] = 0 } };
        var without = Sample.GetAdvice(character).Resistances.Fire;
        var with = Sample.GetAdvice(character with { Passives = new Dictionary<int, int> { [Sample.Nearest[0]] = 0, [node.Id] = 0 } }).Resistances.Fire;

        Assert.True(with > without);
    }
}
