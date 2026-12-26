using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Finds the differences between two stages.
/// </summary>
internal sealed class StageComparer(IBuildGameData gameData)
{
    /// <summary>Compares two stages.</summary>
    /// <param name="from">The stage before.</param>
    /// <param name="to">The stage after.</param>
    /// <param name="character">The character, to only list passives to give back that it has.</param>
    public StageChange Compare(BuildStage from, BuildStage to, CharacterState? character)
    {
        var before = from.Skills.GroupBy(GetKey).ToDictionary(x => x.Key, x => x.First());
        var after = to.Skills.Select(GetKey).ToHashSet();
        var changed = new List<SkillChange>();
        foreach (var skill in to.Skills)
        {
            if (!before.TryGetValue(GetKey(skill), out var old)) continue;

            var added = skill.Supports.Where(x => old.Supports.All(o => GetKey(o) != GetKey(x))).Select(x => x.Name).ToList();
            var removed = old.Supports.Where(x => skill.Supports.All(o => GetKey(o) != GetKey(x))).Select(x => x.Name).ToList();
            var sets = skill.WeaponSets != old.WeaponSets && skill.WeaponSets != Models.WeaponSets.None ? skill.WeaponSets : (Models.WeaponSets?)null;
            if (added.Count + removed.Count > 0 || sets != null) changed.Add(new SkillChange(skill, added, removed, sets));
        }

        var oldPassives = GetPassives(from);
        var newPassives = GetPassives(to);

        // What the character really has counts when all of it is known.
        var owned = character is { PassivesAreComplete: true } ? character.Passives.Keys.ToHashSet() : null;
        return new StageChange
        {
            From = from,
            To = to,
            NewSkills = to.Skills.Where(x => !before.ContainsKey(GetKey(x))).ToList(),
            DroppedSkills = from.Skills.Where(x => !after.Contains(GetKey(x))).ToList(),
            ChangedSkills = changed,
            NewPassives = ToNodes(newPassives.Where(x => !(owned ?? oldPassives).Contains(x))),
            RefundedPassives = newPassives.Count == 0 ? [] : ToNodes((owned ?? oldPassives).Where(x => !newPassives.Contains(x))).Where(x => x.CostsPoint).ToList(),
            NewGear = to.Gear.Where(x => from.Gear.All(old => old.Slot != x.Slot || !IsSame(old, x))).ToList(),
        };
    }

    private static HashSet<int> GetPassives(BuildStage stage) => stage.Passives.Concat(stage.AscendancyPassives).Select(x => x.NodeId).ToHashSet();

    private List<PassiveNode> ToNodes(IEnumerable<int> ids) => ids.Select(gameData.FindPassive).OfType<PassiveNode>().ToList();

    private static string GetKey(StageSkill skill) => skill.GemId ?? NameKey.Of(skill.Name);

    private static string GetKey(StageSupport support) => support.GemId ?? NameKey.Of(support.Name);

    private static bool IsSame(StageItem first, StageItem second) => first.UniqueName == second.UniqueName
                                                                       && (first.UniqueName != null || first.BaseType == second.BaseType && first.Stats.Select(x => x.Text).SequenceEqual(second.Stats.Select(x => x.Text)));
}
