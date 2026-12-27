using Sidekick.Builds.Advice;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

public class GearNeedTests
{
    private static readonly ItemAdvisor Items = new(Fakes.GameData);

    private static readonly BuildAdvisor Advisor = new(Fakes.GameData, Fakes.Campaign, Items);

    private static string Amulet(int spirit) => $"""
        Item Class: Amulets
        Rarity: Rare
        Doom Charm
        Jade Amulet
        --------
        Item Level: 70
        --------
        +90 to maximum Life
        {(spirit > 0 ? $"+{spirit} to Spirit" : "+20% to Cold Resistance")}
        """;

    private static string Boots(string defence) => $"""
        Item Class: Boots
        Rarity: Rare
        Doom Trail
        Some Boots
        --------
        {defence}: 120
        --------
        Item Level: 70
        --------
        +90 to maximum Life
        """;

    private static string Dagger(string stat) => $"""
        Item Class: Daggers
        Rarity: Rare
        Doom Edge
        Glass Shank
        --------
        Item Level: 70
        --------
        {stat} (implicit)
        --------
        150% increased Physical Damage
        """;

    private static BuildAdvice GetAdvice(BuildStage stage, CharacterState? character = null) => Advisor.GetAdvice(
        new BuildGuide { Id = "g", Name = "g", Stages = [stage with { Id = "s", Name = "s" }] },
        (character ?? new CharacterState()) with { Id = "c", Level = 90, ReachedEndgame = true });

    private static List<StagePassive> Passives(string text, int count) => Fakes.GameData.Passives.Values
        .Where(x => x.CostsPoint && !x.IsAscendancy && x.Stats.Any(stat => stat.EndsWith(text, StringComparison.Ordinal)))
        .Take(count)
        .Select(x => new StagePassive { NodeId = x.Id })
        .ToList();

    [Fact]
    public void TheStatOfTheBaseIsNeeded()
    {
        var need = GetAdvice(new BuildStage { Gear = [new StageItem { Slot = GearSlot.Weapon1, BaseType = "Moon Dagger", ItemClass = "Daggers" }], Passives = Passives("with Daggers", 4) }).Needs[GearSlot.Weapon1];

        Assert.Equal("Daggers", need.ItemClass);
        Assert.Equal(["Ambushing Strikes are Lunaris Boosted"], need.BaseStats);
        Assert.True(need.Passives >= 3);

        // A better base has the same stat, and another dagger doesn't.
        Assert.Null(need.GetMisfit(Items.Parse(Dagger("Ambushing Strikes are Lunaris Boosted"))!));
        var other = Items.Parse(Dagger("Gain 10 Life per enemy killed"))!;
        Assert.Contains("Lunaris Boosted", need.GetMisfit(other));
        Assert.Null(need.GetMisfit(other, [GearNeedKind.Base]));
    }

    [Fact]
    public void TheSkillAllSpearsHaveIsNoReason() => Assert.Empty(GetAdvice(new BuildStage { Gear = [new StageItem { Slot = GearSlot.Weapon1, BaseType = "Hardwood Spear", ItemClass = "Spears" }] }).Needs[GearSlot.Weapon1].BaseStats);

    [Fact]
    public void PassivesNameTheWeaponWhenTheGuideDoesNot()
    {
        Assert.Equal("Bows", GetAdvice(new BuildStage { Passives = Passives("with Bows", 4) }).Needs[GearSlot.Weapon1].ItemClass);
        Assert.Null(GetAdvice(new BuildStage { Passives = Passives("with Bows", 1) }).Needs[GearSlot.Weapon1].ItemClass);
    }

    [Fact]
    public void PassivesNameTheDefence()
    {
        var need = GetAdvice(new BuildStage { Passives = Passives("increased Evasion Rating", 6) }).Needs[GearSlot.Boots];

        Assert.Equal(Defences.Evasion, need.Defences);
        Assert.Null(need.GetMisfit(Items.Parse(Boots("Evasion Rating"))!));
        Assert.Contains("evasion", need.GetMisfit(Items.Parse(Boots("Armour"))!));
        Assert.Equal(Defences.None, GetAdvice(new BuildStage()).Needs[GearSlot.Boots].Defences);
    }

    [Fact]
    public void TheBaseOfTheGuideNamesTheDefence()
    {
        var need = GetAdvice(new BuildStage { Gear = [new StageItem { Slot = GearSlot.Boots, BaseType = "Frayed Shoes", ItemClass = "Boots" }] }).Needs[GearSlot.Boots];

        Assert.Equal(Defences.Evasion | Defences.EnergyShield, need.Defences);
        Assert.NotNull(need.GetMisfit(Items.Parse(Boots("Evasion Rating"))!));
    }

    [Theory]
    [InlineData(100, 40)]
    [InlineData(130, 10)]
    [InlineData(200, 0)]
    public void SpiritIsNeededAsFarAsSkillsUseIt(int spirit, int needed)
    {
        var skills = Fakes.GameData.Gems.Where(x => x is { Kind: GemKind.Spirit, IsSpiritPerMinion: false } && x.GetSpirit(1) == 30 && x.Spirit.Count == 1).Take(3).ToList();
        var stage = new BuildStage { Skills = skills.Select(x => new StageSkill { GemId = x.Id, Name = x.Name, Kind = GemKind.Spirit }).ToList() };
        var advice = GetAdvice(stage, new CharacterState { Spirit = spirit, Equipment = new Dictionary<GearSlot, string> { [GearSlot.Amulet] = Amulet(50) } });
        var need = advice.Needs[GearSlot.Amulet];

        Assert.Equal(needed, need.Spirit);
        if (needed == 0) return;

        Assert.Null(need.GetMisfit(Items.Parse(Amulet(needed))!));
        Assert.Contains("this has none", need.GetMisfit(Items.Parse(Amulet(0))!));
        var verdict = Items.Evaluate(Amulet(0), advice.Guide, advice.Character, advice.Stage, advice.Needs);
        Assert.Equal(VerdictKind.Weak, verdict.Kind);
        Assert.Contains("spirit", verdict.Summary);
    }

    [Fact]
    public void TheWornItemIsNoMisfit()
    {
        var advice = GetAdvice(new BuildStage { Passives = Passives("increased Evasion Rating", 6) }, new CharacterState { Equipment = new Dictionary<GearSlot, string> { [GearSlot.Boots] = Boots("Armour") } });

        Assert.Null(Items.Evaluate(Boots("Armour"), advice.Guide, advice.Character, advice.Stage, advice.Needs).Misfit);
    }

    [Fact]
    public void AMixOfDefencesIsFine()
    {
        var need = GetAdvice(new BuildStage { Passives = Passives("increased Evasion Rating", 6) }, new CharacterState { Equipment = new Dictionary<GearSlot, string> { [GearSlot.Boots] = Boots("Energy Shield") } }).Needs[GearSlot.Boots];

        Assert.Equal(Defences.Evasion | Defences.EnergyShield, need.Defences);
        Assert.Null(need.GetMisfit(Items.Parse(Boots("Energy Shield"))!));
        Assert.NotNull(need.GetMisfit(Items.Parse(Boots("Armour"))!));
    }
}
