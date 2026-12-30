using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Engine;

/// <summary>
/// The weapon set a guide uses each skill with. A played character often comes without it.
/// </summary>
internal static class SkillSets
{
    /// <summary>
    /// Gets the number of the weapon set by the name of the skill. Skills that are used with both, or where the guide doesn't say it, are left out.
    /// </summary>
    /// <param name="stage">The stage of the guide, or null without one.</param>
    public static IReadOnlyDictionary<string, int> Get(BuildStage? stage)
    {
        var sets = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var skills in (stage?.Skills ?? []).GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
        {
            var all = skills.Select(x => x.WeaponSets).Distinct().ToList();
            if (all is [WeaponSets.Set1 or WeaponSets.Set2]) sets[skills.Key] = all[0] == WeaponSets.Set1 ? 1 : 2;
        }

        return sets;
    }
}
