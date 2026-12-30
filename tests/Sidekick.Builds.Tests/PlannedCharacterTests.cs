using Sidekick.Builds.Characters;
using Sidekick.Builds.Engine;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Import;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

/// <summary>
/// Characters that only exist as a plan. Those that ask the engine do nothing without one, see <see cref="EngineFixture"/>.
/// </summary>
public class PlannedCharacterTests
{
    private static readonly Dictionary<GearSlot, string> Nothing = [];

    private static readonly PlannedCharacter Shadow = new() { Key = "shadow", ClassName = "Shadow", Ascendancy = "Infiltrator", Level = 80, Stage = PlannedGuides.Daggers, MainSkill = "Viper Strike" };

    private static readonly PlannedCharacter Ranger = new() { Key = "ranger", ClassName = "Ranger", Ascendancy = "Deadeye", Level = 80, Stage = PlannedGuides.Bow, MainSkill = "Tornado Shot" };

    private static PlannedCharacterCode Planner => new(Fakes.GameData, Fakes.Campaign);

    private static int CountNodes(PlannedCharacter character) => Planner.Create(character)!.Root.Descendants("Spec").Single().Attribute("nodes")!.Value.Split(',').Length;

    [Theory]
    [InlineData(1, 0)]
    [InlineData(15, 0)]
    [InlineData(16, -10)]
    [InlineData(33, -20)]
    [InlineData(60, -40)]
    [InlineData(64, -50)]
    [InlineData(65, -60)]
    [InlineData(100, -60)]
    public void PenaltyFollowsTheCampaign(int level, int expected) => Assert.Equal(expected, Planner.GetPenalty(level));

    [Fact]
    public void RewardsPreferResistances()
    {
        var rewards = Planner.GetRewards(80);

        Assert.Contains(new PlannedReward("QuestFlagRewardPassiveTattoo3", 1), rewards);
        Assert.Contains(new PlannedReward("QuestFlagRewardPassiveGemcrustSkullUsed", 0), rewards);
        Assert.DoesNotContain(rewards, x => x.Id.Contains("Logbook"));
        Assert.Empty(Planner.GetRewards(1));
    }

    [Fact]
    public void PassivesStopWhenThePointsAreSpent()
    {
        // The two starts are free. 79 points of levels and 24 of quests pay for 100 passives and 3 for each weapon set.
        var start = 2 + Shadow.Stage.AscendancyPassives.Count;
        Assert.Equal(start + 100 + 3 + 3, CountNodes(Shadow));
        Assert.Equal(2, CountNodes(Shadow with { Level = 1 }));

        // At level 100 all are there. Four are in both sets, and the file has each only once.
        var all = Planner.Create(Shadow with { Level = 100 })!;
        Assert.Equal(start + 100 + 20 + 20 - 4, CountNodes(Shadow with { Level = 100 }));
        Assert.Equal(4, all.Shared.Count);
    }

    [Fact]
    public void GemsFitTheLevel()
    {
        var root = Planner.Create(Shadow with { Level = 22 })!.Root;

        // Blade Vortex and Grim Bargain come later.
        Assert.Equal(["Whirling Blades", "Viper Strike", "Shroud", "Herald of Blood"], root.Descendants("Skill").Select(x => x.Element("Gem")!.Attribute("nameSpec")!.Value));
        foreach (var gem in root.Descendants("Gem"))
        {
            var info = Fakes.GameData.FindGem(gem.Attribute("nameSpec")!.Value)!;
            Assert.True(info.Kind == GemKind.Support ? Fakes.GameData.GetFirstLevel(info) <= 22 : Fakes.GameData.GetRequiredLevel(info, (int)gem.Attribute("level")!) <= 22);
        }
    }

    [Fact]
    public void OnlyJewelsWithKnownStatsAreUsed()
    {
        var socket = Ranger.Stage.Passives.First(x => x.WeaponSet == 0).NodeId;
        var jewel = new StageJewel { NodeId = socket, BaseType = "Emerald", Stats = [new WantedStat { Text = "(6-10)% increased Accuracy Rating" }] };

        Assert.Contains("8% increased Accuracy Rating", Write(jewel).Single());
        Assert.Empty(Write(jewel with { Stats = [new WantedStat { Text = "#% increased Accuracy Rating" }] }));
        Assert.Empty(Write(jewel with { UniqueName = "Prism of Belief" }));
        Assert.Empty(Write(jewel with { NodeId = null }));

        static List<string> Write(StageJewel jewel) => Planner.Create(Ranger with { Stage = Ranger.Stage with { Jewels = [jewel] } })!.Root.Descendants("Item").Select(x => x.Value).ToList();
    }

    [Fact]
    public void ClassCanComeFromTheAscendancy()
    {
        Assert.Equal("Shadow", Planner.Create(Shadow with { ClassName = null })!.ClassName);
        Assert.Equal("Shadow", Planner.Create(Shadow with { ClassName = null, Ascendancy = null })!.ClassName);
        Assert.Null(Planner.Create(Shadow with { ClassName = null, Ascendancy = null, Stage = new BuildStage() }));
    }

    [Fact]
    public async Task CharacterWithoutGear()
    {
        using var fixture = EngineFixture.Create();
        if (fixture == null) return;

        foreach (var character in (PlannedCharacter[])[Shadow, Ranger])
        {
            var numbers = (await fixture.Engine.PlanAsync(character, Nothing))!.Numbers;

            // The penalty is 60. Quests give 10 and a tattoo 5 of each.
            Assert.Equal(-45, numbers.FireTotal);
            Assert.Equal(-45, numbers.ColdTotal);
            Assert.Equal(-45, numbers.LightningTotal);
            Assert.Equal(0, numbers.ChaosTotal);
            Assert.Equal(75, numbers.MaximumFire);
            Assert.Equal(100, numbers.Spirit);
            Assert.Equal(0, numbers.Damage);
            Assert.True(numbers.Life > 1000);
        }

        Assert.Equal(0, (await fixture.Engine.PlanAsync(Shadow with { Key = "young", Level = 1 }, Nothing))!.Numbers.FireTotal);
        Assert.Null(await fixture.Engine.PlanAsync(Shadow with { Key = "nobody", ClassName = null, Ascendancy = null, Stage = new BuildStage() }, Nothing));
    }

    [Fact]
    public async Task GearCounts()
    {
        using var fixture = EngineFixture.Create();
        if (fixture == null) return;

        foreach (var (character, gear) in ((PlannedCharacter, Dictionary<GearSlot, string>)[])[(Shadow, PlannedGear.Daggers), (Ranger, PlannedGear.Bow)])
        {
            var bare = (await fixture.Engine.PlanAsync(character, Nothing))!.Numbers;
            var profile = (await fixture.Engine.PlanAsync(character, gear))!;

            Assert.Equal(character.MainSkill, profile.Skill!.Name);
            Assert.True(profile.Numbers.Damage > 1000);
            Assert.True(profile.Numbers.EnergyShield > bare.EnergyShield + 200);
            Assert.True(profile.Numbers.Evasion > bare.Evasion + 1000);
            Assert.True(profile.Numbers.HitPool > 4 * bare.HitPool);

            // 38 of the body armour, 33 of the boots, 45 of the ring and 29 of the belt.
            Assert.Equal(bare.FireTotal + 145, profile.Numbers.FireTotal);
            Assert.Equal(75, profile.Numbers.Fire);

            // The strongest skill is one of the guide, not the plain attack of the weapon.
            var strongest = (await fixture.Engine.PlanAsync(character with { MainSkill = null }, gear))!;
            Assert.Contains(strongest.Skill!.Name, character.Stage.Skills.Select(x => x.Name));
        }
    }

    [Fact]
    public async Task TryingIsTheSameAsWearing()
    {
        using var fixture = EngineFixture.Create();
        if (fixture == null) return;

        // With all passives, so some of them are in both weapon sets.
        var shadow = Shadow with { Key = "old", Level = 100 };
        await Check(shadow, PlannedGear.Daggers, GearSlot.Ring1, PlannedGear.Ring(41));
        await Check(shadow, PlannedGear.Daggers, GearSlot.BodyArmour, PlannedGear.Jacket(140));
        await Check(shadow, PlannedGear.Daggers, GearSlot.Weapon2, PlannedGear.Dagger.Replace("132%", "170%"));
        await Check(shadow with { MainSkill = "Whirling Blades" }, PlannedGear.Daggers, GearSlot.Weapon1, PlannedGear.Dagger.Replace("132%", "170%"));
        await Check(shadow, PlannedGear.Daggers, GearSlot.Offhand2, "");
        await Check(Ranger, PlannedGear.Bow, GearSlot.Weapon1, PlannedGear.Warbow.Replace("128%", "170%"));
        await Check(Ranger, PlannedGear.Bow, GearSlot.Offhand1, "");

        // The quiver can't stay with a dagger, and the dagger in the off hand not with a bow.
        await Check(Ranger, PlannedGear.Bow, GearSlot.Weapon1, PlannedGear.Dagger);
        await Check(Ranger, PlannedGear.Daggers, GearSlot.Weapon1, PlannedGear.Warbow);
        await Check(Ranger, PlannedGear.Bow, GearSlot.Weapon1, "");

        async Task Check(PlannedCharacter character, Dictionary<GearSlot, string> gear, GearSlot slot, string item)
        {
            var tried = (await fixture.Engine.TryInPlaceAsync(character, gear, slot, [item]))!.Single()!;
            var worn = (await fixture.Engine.PlanAsync(character, new Dictionary<GearSlot, string>(gear) { [slot] = item }))!.Numbers;

            Assert.Equal(worn.Damage, tried.Damage, 3);
            Assert.Equal(worn.OtherDamage ?? 0, tried.OtherDamage ?? 0, 3);
            Assert.Equal(worn.HitPool, tried.HitPool, 3);
            Assert.Equal(worn.FireTotal, tried.FireTotal, 3);
            Assert.Equal(worn.Evasion, tried.Evasion, 3);
            Assert.Equal(worn.Dexterity, tried.Dexterity, 3);
        }
    }

    [Fact]
    public async Task BothWeaponSetsCount()
    {
        using var fixture = EngineFixture.Create();
        if (fixture == null) return;

        var profile = (await fixture.Engine.PlanAsync(Shadow, PlannedGear.Daggers))!;
        Assert.Equal("Viper Strike", profile.Skill!.Name);
        Assert.Equal(2, profile.Skill.Set);
        Assert.Equal(1, profile.Other!.Set);
        Assert.Contains(profile.Other.Name, (string[])["Whirling Blades", "Blade Vortex"]);
        Assert.Equal(profile.Other.Damage, profile.Numbers.OtherDamage!.Value, 3);

        // The other way round it is the same character.
        var swapped = (await fixture.Engine.PlanAsync(Shadow with { MainSkill = profile.Other.Name }, PlannedGear.Daggers))!;
        Assert.Equal("Viper Strike", swapped.Other!.Name);
        Assert.Equal(profile.Numbers.Damage, swapped.Numbers.OtherDamage!.Value, 3);
        Assert.Equal(profile.Numbers.OtherDamage!.Value, swapped.Numbers.Damage, 3);

        // Each weapon only helps the skill it is used with, a ring helps both.
        var better = PlannedGear.Dagger.Replace("132%", "170%");
        var first = new NumbersChange(profile.Numbers, await TryAsync(Shadow, GearSlot.Weapon1, better));
        var second = new NumbersChange(profile.Numbers, await TryAsync(Shadow, GearSlot.Weapon2, better));
        var ring = new NumbersChange(profile.Numbers, await TryAsync(Shadow, GearSlot.Ring1, PlannedGear.Ring(20) + "\nAdds 10 to 20 Physical Damage to Attacks"));
        Assert.Equal(0, first.MainDamage!.Value, 3);
        Assert.True(first.OtherDamage > 3);
        Assert.Equal(0, second.OtherDamage!.Value, 3);
        Assert.True(second.MainDamage > 3);
        Assert.Equal(1 + (first.Damage!.Value / 100), Math.Sqrt(1 + (first.OtherDamage!.Value / 100)), 6);
        Assert.Equal(1 + (second.Damage!.Value / 100), Math.Sqrt(1 + (second.MainDamage!.Value / 100)), 6);
        Assert.True(ring is { MainDamage: > 3, OtherDamage: > 3 });

        // One set, one skill. What the guide has for the other set does nothing without a weapon.
        var ranger = (await fixture.Engine.PlanAsync(Ranger, PlannedGear.Bow))!;
        Assert.Equal(1, ranger.Skill!.Set);
        Assert.Null(ranger.Other);
        Assert.Null(ranger.Numbers.OtherDamage);
        Assert.Equal(ranger.Numbers.Damage, ranger.Numbers.CombinedDamage);

        // A skill that was asked for stays the same with every gear, and an empty one means none.
        Assert.Equal("Blade Vortex", (await fixture.Engine.PlanAsync(Shadow with { OtherSkill = "Blade Vortex" }, PlannedGear.Daggers))!.Other!.Name);
        Assert.Null((await fixture.Engine.PlanAsync(Shadow with { OtherSkill = "" }, PlannedGear.Daggers))!.Other);

        async Task<CharacterNumbers> TryAsync(PlannedCharacter character, GearSlot slot, string item) => (await fixture.Engine.TryInPlaceAsync(character, PlannedGear.Daggers, slot, [item]))!.Single()!;
    }

    [Fact]
    public async Task ItemsAreTriedInOrder()
    {
        using var fixture = EngineFixture.Create();
        if (fixture == null) return;

        // More than fit in one question.
        var rings = Enumerable.Range(1, 60).Select(PlannedGear.Ring).ToList();
        var results = (await fixture.Engine.TryInPlaceAsync(Shadow, PlannedGear.Daggers, GearSlot.Ring1, [.. rings, PlannedGear.Dagger, "Nonsense", ""]))!;

        Assert.Equal(63, results.Count);
        for (var i = 1; i < 60; i++) Assert.Equal(results[i - 1]!.FireTotal + 1, results[i]!.FireTotal);
        Assert.Null(results[60]);
        Assert.Null(results[61]);
        Assert.Equal(results[0]!.FireTotal - 26, results[62]!.FireTotal);

        // Only a few characters have a third ring.
        Assert.Null((await fixture.Engine.TryInPlaceAsync(Shadow, PlannedGear.Daggers, GearSlot.Ring3, [rings[0]]))!.Single());
    }

    [Fact]
    public async Task MissingAttributesShow()
    {
        using var fixture = EngineFixture.Create();
        if (fixture == null) return;

        // The guide's bow needs 52 dexterity, this one 163.
        var gear = new Dictionary<GearSlot, string> { [GearSlot.Weapon1] = PlannedGear.Warbow };
        var needy = (await fixture.Engine.PlanAsync(Ranger, gear))!.Numbers;
        Assert.True(needy.Dexterity > 0);

        gear[GearSlot.Ring1] = PlannedGear.Ring(20) + "\n+20 to Dexterity";
        Assert.Equal(needy.Dexterity - 20, (await fixture.Engine.PlanAsync(Ranger, gear))!.Numbers.Dexterity);
    }

    [Fact]
    public async Task PlannedAndPlayedCharactersDoNotMix()
    {
        using var fixture = EngineFixture.Create();
        if (fixture == null) return;

        var root = Planner.Create(Ranger with { Level = 50 })!.Root;

        // The number of the Ranger, which the engine puts into a plan by itself.
        root.Descendants("Spec").Single().SetAttributeValue("classInternalId", 2);
        var played = await fixture.Tracker.AddAsync("Test", "Ranger", 50);
        await fixture.Tracker.UpdateAsync(played.Id, x => x with { Code = PobCode.Encode(root) });
        await fixture.Tracker.SelectAsync(played.Id);

        var before = (await fixture.Engine.GetProfileAsync())!.Numbers;
        var plan = (await fixture.Engine.PlanAsync(Shadow, PlannedGear.Daggers))!.Numbers;
        Assert.NotEqual(before.Life, plan.Life);

        // Everything at once.
        var asked = Enumerable.Range(0, 4).Select(_ => (Profile: fixture.Engine.GetProfileAsync(), Plan: fixture.Engine.PlanAsync(Shadow, PlannedGear.Daggers), Try: fixture.Engine.TryInPlaceAsync(Ranger, PlannedGear.Bow, GearSlot.Ring1, [PlannedGear.Ring(20)]), Compare: fixture.Engine.CompareAsync([PlannedGear.Ring(20)]))).ToList();
        var ranger = (await fixture.Engine.PlanAsync(Ranger, PlannedGear.Bow))!.Numbers;
        foreach (var (profile, planned, tried, compared) in asked)
        {
            Assert.Equal(before, (await profile)!.Numbers);
            Assert.Equal(plan.HitPool, (await planned)!.Numbers.HitPool, 3);
            Assert.Equal(plan.Damage, (await planned)!.Numbers.Damage, 3);
            Assert.Equal(ranger.HitPool, (await tried)!.Single()!.HitPool, 3);
            Assert.Equal(before.Life, (await compared)!.Single()[0].Change.Before.Life);
        }
    }
}
