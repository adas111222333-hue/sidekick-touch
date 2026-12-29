using System.Xml.Linq;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Engine;
using Sidekick.Builds.Import;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

/// <summary>
/// Other gear on the character that is played. Those that ask the engine do nothing without one, see <see cref="EngineFixture"/>.
/// </summary>
public class PlayedPlanTests
{
    private static readonly PlannedCharacter Guide = new() { Key = "guide", ClassName = "Shadow", Ascendancy = "Infiltrator", Level = 80, Stage = PlannedGuides.Daggers, MainSkill = "Viper Strike" };

    /// <summary>
    /// A character with better gems than the plan expects, in a fight like poe.ninja describes it.
    /// </summary>
    private static CharacterState CreatePlayed(EngineFixture? fixture)
    {
        var root = new PlannedCharacterCode(Fakes.GameData, Fakes.Campaign).Create(Guide)!.Root;
        foreach (var gem in root.Descendants("Gem")) gem.SetAttributeValue("quality", 20);
        root.Descendants("Spec").Single().SetAttributeValue("classInternalId", 4);
        var fight = root.Descendants("ConfigSet").Single();
        fight.Add(new XElement("Input", new XAttribute("name", "conditionCritRecently"), new XAttribute("boolean", "true")));
        fight.Add(new XElement("Input", new XAttribute("name", "questSomething"), new XAttribute("string", "+5% to Fire Resistance")));
        return new CharacterState { Id = "me", ClassName = "Shadow", Ascendancy = "Infiltrator", Level = 80, Code = PobCode.Encode(root), Equipment = PlannedGear.Daggers, MainSkill = fixture == null ? null : Guide.MainSkill };
    }

    [Fact]
    public void FightIsTakenWithoutQuests()
    {
        var fight = PlannedCharacterCode.GetFight(CreatePlayed(null)).ToList();

        Assert.Equal("conditionCritRecently", (string?)Assert.Single(fight).Attribute("name"));
        Assert.Empty(PlannedCharacterCode.GetFight(null));
        Assert.Contains(new PlannedCharacterCode(Fakes.GameData, Fakes.Campaign).Create(Guide with { Played = CreatePlayed(null) })!.Root.Descendants("Input"), x => (string?)x.Attribute("name") == "conditionCritRecently");
    }

    [Fact]
    public async Task OwnGearHasTheSameNumbersInAPlan()
    {
        using var fixture = EngineFixture.Create();
        if (fixture == null) return;

        var played = CreatePlayed(fixture);
        var added = await fixture.Tracker.AddAsync("Test", "Shadow", 80);
        await fixture.Tracker.UpdateAsync(added.Id, _ => played with { Id = added.Id });
        await fixture.Tracker.SelectAsync(added.Id);
        var real = (await fixture.Engine.GetProfileAsync())!;

        var plan = Guide with { Key = "me", Played = fixture.Tracker.Current, IsPlayed = true };
        var worn = (await fixture.Engine.PlanAsync(plan, played.Equipment))!;

        Assert.Equal(real.Skill!.Name, worn.Skill!.Name);
        Assert.Equal(real.Numbers.Damage, worn.Numbers.Damage, 3);
        Assert.Equal(real.Numbers.HitPool, worn.Numbers.HitPool, 3);
        Assert.Equal(real.Numbers.FireTotal, worn.Numbers.FireTotal, 3);

        // The gems of the player count, not those of the guide.
        var guide = (await fixture.Engine.PlanAsync(Guide with { Played = played }, played.Equipment))!;
        Assert.True(guide.Numbers.Damage > 1000);
        Assert.True(worn.Numbers.Damage > guide.Numbers.Damage);
        Assert.True((await fixture.Engine.PlanAsync(plan, new Dictionary<GearSlot, string>()))!.Numbers.HitPool < worn.Numbers.HitPool);
    }
}
