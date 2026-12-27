using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Works out which skills and supports can be used, and at which level.
/// </summary>
internal sealed class SkillsAdvisor(IBuildGameData gameData)
{
    /// <summary>Works out the skills.</summary>
    /// <param name="facts">The character.</param>
    public SkillsAdvice GetAdvice(CharacterFacts facts)
    {
        var all = facts.Stage.Skills.Select(x => GetSkill(x, facts)).ToList();
        return new SkillsAdvice
        {
            All = all,
            Groups = GetGroups(all, facts.Stage),
            NotNeeded = GetNotNeeded(facts),
        };
    }

    /// <summary>The spirit a skill uses with its supports.</summary>
    /// <param name="skill">The skill in the guide.</param>
    /// <param name="gem">The gem.</param>
    /// <param name="gemLevel">The gem level.</param>
    /// <param name="level">The character's level, for the supports that can be used.</param>
    public int GetSpirit(StageSkill skill, GemInfo? gem, int gemLevel, int level)
    {
        var own = gem?.GetSpirit(Math.Max(1, gemLevel)) ?? 0;

        // How many minions there are is only in the guide. For anything else the game data knows better, because the guide shows its own gem level.
        if (own == 0 || gem!.IsSpiritPerMinion) return skill.Spirit is { } given && given >= own ? given : own;

        var more = 1d;
        foreach (var support in skill.Supports.Where(x => (x.FromLevel ?? 1) <= level).Select(x => gameData.FindGem(x.GemId)).OfType<GemInfo>()) more *= 1 + support.ReservationMorePercent / 100d;
        return (int)Math.Ceiling(Math.Round(own * more, 3));
    }

    private SkillAdvice GetSkill(StageSkill skill, CharacterFacts facts)
    {
        var level = facts.Level;
        var gem = gameData.FindGem(skill.GemId);
        var from = Math.Max(skill.FromLevel ?? 1, gem == null ? 1 : gameData.GetFirstLevel(gem));
        var usable = gem == null ? 0 : gameData.GetUsableGemLevel(gem, level);

        if (IsKeptLow(skill, facts.Stage) && usable > skill.GemLevel) usable = skill.GemLevel!.Value;

        var owned = skill.GemId != null && facts.Character.Gems.TryGetValue(skill.GemId, out var value) ? value : (int?)null;
        var isDone = owned != null || facts.Character.DoneSteps.Contains(StepIds.Gem(skill.GemId ?? skill.Name));
        return new SkillAdvice
        {
            Skill = skill,
            Gem = gem,
            State = isDone || gem?.Kind == GemKind.Granted ? AdviceState.Done : level >= from && level <= (skill.ToLevel ?? 100) ? AdviceState.Next : AdviceState.Later,
            FromLevel = from,
            GemLevel = owned is > 0 ? owned : null,
            UsableGemLevel = usable,
            NextGemLevelAt = gem == null || usable == 0 ? null : Enumerable.Range(level + 1, Math.Max(0, 100 - level)).Where(x => gameData.GetUsableGemLevel(gem, x) > usable).Select(x => (int?)x).FirstOrDefault(),
            Requirement = gem == null || usable == 0 ? default : gameData.GetAttributeRequirement(gem, usable),
            Spirit = GetSpirit(skill, gem, owned is > 0 ? owned.Value : usable, level),
            Supports = skill.Supports.Select(x => GetSupport(x, skill, facts, from)).ToList(),
            Warning = GetWarning(skill, gem, facts),
        };
    }

    /// <summary>
    /// Authors keep some gems at a low level on purpose, e.g. "Level 1" for its mana cost or level 12 for the attributes it needs. In a stage where other gems
    /// are at the top, a much lower one is no gem that just wasn't leveled yet.
    /// </summary>
    /// <param name="skill">The skill.</param>
    /// <param name="stage">Its stage.</param>
    internal static bool IsKeptLow(StageSkill skill, BuildStage stage)
    {
        const int Top = 18;
        const int Low = 15;
        return skill.GemLevel is 1 or 2 || skill.GemLevel <= Low && stage.Skills.Any(x => x.GemLevel >= Top);
    }

    private SupportAdvice GetSupport(StageSupport support, StageSkill skill, CharacterFacts facts, int skillFrom)
    {
        var gem = gameData.FindGem(support.GemId);
        var from = Math.Max(Math.Max(support.FromLevel ?? 1, skillFrom), gem == null ? 1 : gameData.GetFirstLevel(gem));
        var isDone = facts.Character.DoneSteps.Contains(StepIds.Support(skill.GemId ?? skill.Name, support.GemId ?? support.Name)) || HasAsGood(gem, facts);
        return new SupportAdvice(support, gem, isDone ? AdviceState.Done : facts.Level >= from ? AdviceState.Next : AdviceState.Later, from);
    }

    /// <summary>Supports come in tiers. A better one of the same family is as good as the one in the guide.</summary>
    private bool HasAsGood(GemInfo? wanted, CharacterFacts facts)
    {
        if (wanted == null) return false;

        return facts.Character.Gems.ContainsKey(wanted.Id)
               || wanted is { Family: not null, UncutLevel: > 0 } && facts.Character.Gems.Keys.Select(gameData.FindGem).Any(x => x?.Family == wanted.Family && x!.UncutLevel >= wanted.UncutLevel);
    }

    /// <summary>A skill that can't be used with the weapon that is worn in its set is the most common reason for "it does nothing".</summary>
    private static string? GetWarning(StageSkill skill, GemInfo? gem, CharacterFacts facts)
    {
        if (gem == null || gem.Weapons.Count == 0) return null;

        var sets = new[] { (Set: WeaponSets.Set1, Number: 1, Main: GearSlot.Weapon1, Off: GearSlot.Offhand1), (Set: WeaponSets.Set2, Number: 2, Main: GearSlot.Weapon2, Off: GearSlot.Offhand2), (Set: WeaponSets.Set3, Number: 3, Main: GearSlot.Weapon3, Off: GearSlot.Offhand3) }
            .Where(x => skill.WeaponSets == WeaponSets.None || skill.WeaponSets.HasFlag(x.Set))
            .Select(x => (x.Number, Fits: facts.Items.ContainsKey(x.Main) ? WeaponFit.Fits(gem, facts.Items[x.Main].ItemClass, facts.Items.GetValueOrDefault(x.Off)?.ItemClass) : null))
            .Where(x => x.Fits != null)
            .ToList();
        if (sets.Count == 0 || sets.Any(x => x.Fits == true)) return null;

        var weapon = string.Join(" or ", gem.Weapons.Take(2));
        return skill.WeaponSets == WeaponSets.None ? $"Needs {weapon}." : $"Needs {weapon} in weapon set {sets[0].Number}.";
    }

    private static List<SkillGroup> GetGroups(List<SkillAdvice> all, BuildStage stage)
    {
        var persistent = all.Where(x => x.Gem?.Kind == GemKind.Spirit || x.Spirit > 0).ToList();
        var active = all.Except(persistent).ToList();
        var result = new List<SkillGroup>();
        Add(WeaponSets.Set1, "Weapon set 1", GearSlot.Weapon1, GearSlot.Offhand1);
        Add(WeaponSets.Set2, "Weapon set 2", GearSlot.Weapon2, GearSlot.Offhand2);
        Add(WeaponSets.Set3, "Weapon set 3", GearSlot.Weapon3, GearSlot.Offhand3);

        var rest = active.Where(x => x.Skill.WeaponSets is not (WeaponSets.Set1 or WeaponSets.Set2 or WeaponSets.Set3)).ToList();
        if (rest.Count > 0) result.Add(new SkillGroup(result.Count == 0 ? WeaponSets.None : WeaponSets.Both, result.Count == 0 ? "Skills" : "Any weapon set", result.Count == 0 ? GetWeapons(stage, GearSlot.Weapon1, GearSlot.Offhand1) : null, rest));
        if (persistent.Count > 0) result.Add(new SkillGroup(WeaponSets.None, "Always on", null, persistent));
        return result;

        void Add(WeaponSets set, string title, GearSlot main, GearSlot off)
        {
            var skills = active.Where(x => x.Skill.WeaponSets == set).ToList();
            if (skills.Count > 0) result.Add(new SkillGroup(set, title, GetWeapons(stage, main, off), skills));
        }
    }

    private static string? GetWeapons(BuildStage stage, GearSlot main, GearSlot off)
    {
        var names = new[] { main, off }.Select(x => stage.GetGear(x).FirstOrDefault()?.GetTitle()).OfType<string>().ToList();
        return names.Count == 0 ? null : string.Join(" + ", names);
    }

    private List<string> GetNotNeeded(CharacterFacts facts)
    {
        var used = facts.Stage.Skills.SelectMany(x => x.Supports.Select(s => s.GemId).Prepend(x.GemId)).OfType<string>().ToHashSet();
        return facts.Character.Gems.Keys.Where(x => !used.Contains(x)).Select(gameData.FindGem).Where(x => x is { UncutLevel: > 0 }).Select(x => x!.Name).Order().ToList();
    }
}
