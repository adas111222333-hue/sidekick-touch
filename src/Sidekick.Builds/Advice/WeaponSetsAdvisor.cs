using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Compares the weapon sets of the character with those of the guide.
/// </summary>
internal sealed class WeaponSetsAdvisor(IBuildGameData gameData)
{
    /// <summary>With fewer weapon set passives, it can still be a coincidence that they are all in the other set.</summary>
    private const int EnoughPassives = 3;

    private static readonly (int Set, GearSlot Main, GearSlot Off)[] Slots = [(1, GearSlot.Weapon1, GearSlot.Offhand1), (2, GearSlot.Weapon2, GearSlot.Offhand2)];

    /// <summary>
    /// Whether the character uses set 1 for what the guide has in set 2 and the other way around. Passives that are in the other set while the weapons are
    /// not is no choice but a mistake, so that doesn't count.
    /// </summary>
    /// <param name="facts">The character.</param>
    public bool IsSwapped(CharacterFacts facts)
    {
        var weapons = CompareWeapons(facts);
        return ComparePassives(facts) switch
        {
            true => weapons != false,
            false => false,
            _ => weapons == true,
        };
    }

    /// <summary>The same stage with set 1 and 2 the other way around.</summary>
    /// <param name="stage">The stage.</param>
    public static BuildStage Swap(BuildStage stage) => stage with
    {
        Passives = Swap(stage.Passives),
        OtherTrees = stage.OtherTrees.Select(x => x with { Passives = Swap(x.Passives) }).ToList(),
        Skills = stage.Skills.Select(x => x with { WeaponSets = Swap(x.WeaponSets) }).ToList(),
        Gear = stage.Gear.Select(x => x with { Slot = Swap(x.Slot) }).ToList(),
        GearPriority = stage.GearPriority.Select(Swap).ToList(),
    };

    /// <summary>Makes the comparison.</summary>
    /// <param name="facts">The character, with a stage that is already turned around when needed.</param>
    /// <param name="skills">The skills.</param>
    /// <param name="isSwapped">Whether the stage was turned around.</param>
    public WeaponSetsAdvice GetAdvice(CharacterFacts facts, SkillsAdvice skills, bool isSwapped)
    {
        var stage = facts.Stage;
        var isUsed = stage.Passives.Any(x => x.WeaponSet > 0) || stage.Skills.Any(x => x.WeaponSets is WeaponSets.Set1 or WeaponSets.Set2) || GetClass(stage, GearSlot.Weapon2) != null;
        if (!isUsed) return new WeaponSetsAdvice();

        var isKnown = facts.Character.PassivesAreComplete && facts.KnownPassives.Count > 0;
        return new WeaponSetsAdvice
        {
            IsUsed = true,
            IsSwapped = isSwapped,
            PassivesAreKnown = isKnown,
            WrongPassives = isKnown ? GetWrongPassives(facts) : [],
            PassivesAreSwapped = isKnown && ComparePassives(facts) == true,
            Weapons = Slots.SelectMany(x => new[] { (x.Set, Slot: x.Main), (x.Set, Slot: x.Off) })
                .Select(x => (x.Set, x.Slot, Wanted: GetClass(stage, x.Slot)))
                .Where(x => x.Wanted != null)
                .Select(x => new WeaponCheck(x.Set, x.Slot, x.Wanted!, facts.Items.GetValueOrDefault(x.Slot)?.ItemClass))
                .ToList(),
            Skills = skills.All.Where(x => x.State != AdviceState.Later).Select(x => GetSkill(x, facts)).OfType<SkillSet>().DistinctBy(x => (x.Skill.Skill.GemId ?? x.Skill.Skill.Name, x.WeaponSet)).OrderBy(x => x.WeaponSet).ToList(),
        };
    }

    private List<PassiveInWrongSet> GetWrongPassives(CharacterFacts facts)
    {
        // An author can have the same passive in both sets.
        var wanted = facts.Stage.Passives.ToLookup(x => x.NodeId, x => x.WeaponSet);
        return facts.Character.Passives

            // A normal point counts for both sets, so it is never wrong.
            .Where(x => x.Value > 0 && wanted.Contains(x.Key) && !wanted[x.Key].Contains(x.Value))
            .Select(x => (Node: gameData.FindPassive(x.Key), Set: x.Value, Wanted: wanted[x.Key].First()))
            .Where(x => x.Node is { CostsPoint: true })
            .Select(x => new PassiveInWrongSet(gameData.GetPassiveFor(x.Node!, facts.ClassName), x.Set, x.Wanted))
            .OrderByDescending(x => PassiveRoute.IsGoal(x.Node))
            .ThenBy(x => x.WeaponSet)
            .ToList();
    }

    /// <summary>The set the guide says, or else the only one whose weapon works with the skill.</summary>
    private SkillSet? GetSkill(SkillAdvice skill, CharacterFacts facts)
    {
        var set = skill.Skill.WeaponSets switch
        {
            WeaponSets.Set1 => 1,
            WeaponSets.Set2 => 2,
            _ => 0,
        };
        var isFromWeapon = false;
        if (set == 0 && skill.Skill.WeaponSets == WeaponSets.None && skill.Gem is { Weapons.Count: > 0, Kind: not GemKind.Spirit } gem)
        {
            var fits = Slots.Select(x => WeaponFit.Fits(gem, GetClass(facts.Stage, x.Main), GetClass(facts.Stage, x.Off))).ToList();
            set = fits is [true, false] ? 1 : fits is [false, true] ? 2 : 0;
            isFromWeapon = true;
        }

        return set == 0 ? null : new SkillSet(skill, set, isFromWeapon, facts.Character.DoneSteps.Contains(StepIds.SkillSet(skill.Skill.GemId ?? skill.Skill.Name, set)));
    }

    /// <summary>True when most weapon set passives are in the other set, false when not, null when there are too few to say.</summary>
    private static bool? ComparePassives(CharacterFacts facts)
    {
        if (!facts.Character.PassivesAreComplete) return null;

        var wanted = facts.Stage.Passives.Where(x => x.WeaponSet is 1 or 2).ToLookup(x => x.NodeId, x => x.WeaponSet);
        var own = facts.Character.Passives.Where(x => x.Value is 1 or 2 && wanted.Contains(x.Key)).ToList();
        if (own.Count < EnoughPassives) return null;

        var right = own.Count(x => wanted[x.Key].Contains(x.Value));
        return own.Count - right > right;
    }

    /// <summary>True when the weapons are in the other set, false when they are where the guide has them, null when it can't be said.</summary>
    private bool? CompareWeapons(CharacterFacts facts)
    {
        var (first, second) = (GetClass(facts.Stage, GearSlot.Weapon1), GetClass(facts.Stage, GearSlot.Weapon2));
        var (ownFirst, ownSecond) = (facts.Items.GetValueOrDefault(GearSlot.Weapon1)?.ItemClass, facts.Items.GetValueOrDefault(GearSlot.Weapon2)?.ItemClass);
        if (first == null || second == null || first == second || ownFirst == null || ownSecond == null) return null;

        return (ownFirst, ownSecond) == (second, first) ? true : (ownFirst, ownSecond) == (first, second) ? false : null;
    }

    private string? GetClass(BuildStage stage, GearSlot slot) => stage.GetGear(slot).Select(x => x.ItemClass ?? gameData.FindUnique(x.UniqueName)?.ItemClass ?? gameData.FindBase(x.BaseType)?.ItemClass).FirstOrDefault(x => x != null);

    private static List<StagePassive> Swap(IReadOnlyList<StagePassive> passives) => passives.Select(x => x with
    {
        WeaponSet = x.WeaponSet switch
        {
            1 => 2,
            2 => 1,
            _ => x.WeaponSet,
        },
    }).ToList();

    private static WeaponSets Swap(WeaponSets sets) => sets switch
    {
        WeaponSets.Set1 => WeaponSets.Set2,
        WeaponSets.Set2 => WeaponSets.Set1,
        _ => sets,
    };

    private static GearSlot Swap(GearSlot slot) => slot switch
    {
        GearSlot.Weapon1 => GearSlot.Weapon2,
        GearSlot.Weapon2 => GearSlot.Weapon1,
        GearSlot.Offhand1 => GearSlot.Offhand2,
        GearSlot.Offhand2 => GearSlot.Offhand1,
        _ => slot,
    };
}
