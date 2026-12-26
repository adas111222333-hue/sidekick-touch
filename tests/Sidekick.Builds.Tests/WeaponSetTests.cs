using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

public class WeaponSetTests
{
    private const string Bow = """
        Item Class: Bows
        Rarity: Normal
        Crude Bow
        --------
        Item Level: 1
        """;

    private const string Spear = """
        Item Class: Spears
        Rarity: Normal
        Hardwood Spear
        --------
        Item Level: 1
        """;

    /// <summary>The sample with a bow in set 1 and a spear in set 2, and two skills whose set the guide doesn't say.</summary>
    private static BuildGuide Guide { get; } = Sample.Guide with
    {
        Stages = Sample.Guide.Stages.Select(x => x with
        {
            Gear =
            [
                new StageItem { Slot = GearSlot.Weapon1, ItemClass = "Bows" },
                new StageItem { Slot = GearSlot.Weapon2, ItemClass = "Spears" },
            ],
            Skills = [Sample.Skill("Lightning Arrow", WeaponSets.None), Sample.Skill("Whirling Slash", WeaponSets.None), Sample.Skill("Berserk", WeaponSets.Set1)],
        }).ToList(),
    };

    private static IReadOnlyList<StagePassive> InSets => Guide.Stages[^1].Passives.Where(x => x.WeaponSet > 0).ToList();

    private static CharacterState Character(Func<StagePassive, int> getSet, string? first = null, string? second = null) => Sample.Character(80) with
    {
        ReachedEndgame = true,
        PassivesAreComplete = true,
        Passives = Guide.Stages[^1].Passives.ToDictionary(x => x.NodeId, getSet),
        Equipment = new[] { (GearSlot.Weapon1, first), (GearSlot.Weapon2, second) }.Where(x => x.Item2 != null).ToDictionary(x => x.Item1, x => x.Item2!),
    };

    private static BuildAdvice GetAdvice(CharacterState character) => Sample.GetAdvice(character, Guide);

    private static int Other(int set) => set == 0 ? 0 : 3 - set;

    [Fact]
    public void NothingIsWrongWhenItIsLikeTheGuide()
    {
        var advice = GetAdvice(Character(x => x.WeaponSet, Bow, Spear));

        Assert.True(advice.WeaponSets.PassivesAreKnown);
        Assert.False(advice.WeaponSets.IsSwapped);
        Assert.Equal(0, advice.WeaponSets.Mistakes);
        Assert.True(advice.WeaponSets.Weapons.All(x => x.IsRight == true));
        Assert.DoesNotContain(advice.AllSteps, x => x.Kind == StepKind.WrongSet);
    }

    [Fact]
    public void APassiveInTheOtherSetIsFound()
    {
        var wrong = InSets[0];
        var advice = GetAdvice(Character(x => x.NodeId == wrong.NodeId ? Other(x.WeaponSet) : x.WeaponSet, Bow, Spear));

        var found = Assert.Single(advice.WeaponSets.WrongPassives);
        Assert.Equal(wrong.NodeId, found.Node.Id);
        Assert.Equal(wrong.WeaponSet, found.WantedSet);
        Assert.Equal(Other(wrong.WeaponSet), found.WeaponSet);
        Assert.Contains(advice.NextSteps, x => x.Kind == StepKind.WrongSet && x.NodeIds.Contains(wrong.NodeId));
    }

    [Fact]
    public void ANormalPassiveInOnlyOneSetIsFound()
    {
        var wrong = Sample.Nearest[20];
        var advice = GetAdvice(Character(x => x.NodeId == wrong ? 1 : x.WeaponSet));

        Assert.Equal(0, Assert.Single(advice.WeaponSets.WrongPassives).WantedSet);
    }

    [Fact]
    public void ANormalPointInsteadOfAWeaponSetPointIsFine()
    {
        var advice = GetAdvice(Character(x => x.NodeId == InSets[0].NodeId ? 0 : x.WeaponSet));

        Assert.Empty(advice.WeaponSets.WrongPassives);
    }

    [Fact]
    public void SetsThatAreTheOtherWayAroundAreFine()
    {
        var advice = GetAdvice(Character(x => Other(x.WeaponSet), Spear, Bow));

        Assert.True(advice.WeaponSets.IsSwapped);
        Assert.Equal(0, advice.WeaponSets.Mistakes);

        // Everything else is said the way the player has it.
        Assert.Equal(2, advice.WeaponSets.Skills.Single(x => x.Skill.Skill.Name == "Lightning Arrow").WeaponSet);
        Assert.Equal("Spears", advice.Stage.GetGear(GearSlot.Weapon1).Single().ItemClass);
    }

    [Fact]
    public void PassivesInTheOtherSetThanTheWeaponsAreAMistake()
    {
        var advice = GetAdvice(Character(x => Other(x.WeaponSet), Bow, Spear));

        Assert.False(advice.WeaponSets.IsSwapped);
        Assert.True(advice.WeaponSets.PassivesAreSwapped);
        Assert.Equal(InSets.Count, advice.WeaponSets.WrongPassives.Count);
    }

    [Fact]
    public void WeaponsInTheOtherSetThanThePassivesAreAMistake()
    {
        var advice = GetAdvice(Character(x => x.WeaponSet, Spear, Bow));

        Assert.False(advice.WeaponSets.IsSwapped);
        Assert.Equal(2, advice.WeaponSets.Weapons.Count(x => x.IsRight == false));
    }

    [Fact]
    public void WithoutTheTreeNothingIsSaidAboutIt()
    {
        var advice = GetAdvice(Sample.Character(80));

        Assert.True(advice.WeaponSets.IsUsed);
        Assert.False(advice.WeaponSets.PassivesAreKnown);
        Assert.Equal(0, advice.WeaponSets.Mistakes);
    }

    [Fact]
    public void ASkillGoesToTheSetWithItsWeapon()
    {
        var skills = GetAdvice(Character(x => x.WeaponSet, Bow, Spear)).WeaponSets.Skills;

        Assert.Equal(1, skills.Single(x => x.Skill.Skill.Name == "Lightning Arrow").WeaponSet);
        Assert.Equal(2, skills.Single(x => x.Skill.Skill.Name == "Whirling Slash").WeaponSet);
        Assert.False(skills.Single(x => x.Skill.Skill.Name == "Berserk").IsFromWeapon);
    }
}
