using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// Knows which skill levels help a build. A weapon with more levels can beat one with more damage, and a search that only goes by the damage never finds it.
/// </summary>
internal static class LevelStat
{
    /// <summary>
    /// Gets the stat for a slot, the way it is looked for.
    /// </summary>
    /// <param name="gameData">Knows the gems.</param>
    /// <param name="stage">The stage of the guide.</param>
    /// <param name="slot">The slot.</param>
    /// <returns>The stat, or null when no skill of the slot gets levels from gear.</returns>
    public static string? Find(IBuildGameData gameData, BuildStage stage, GearSlot slot)
    {
        var set = slot.IsWeapon() ? slot.GetWeaponSet() : WeaponSets.None;
        return stage.Skills
            .Where(x => set == WeaponSets.None || x.WeaponSets == WeaponSets.None || x.WeaponSets.HasFlag(set))
            .Select(x => (Stat: Get(gameData.FindGem(x.GemId) ?? gameData.FindGem(x.Name)), Weight: 1 + x.Supports.Count))
            .Where(x => x.Stat != null)
            .GroupBy(x => x.Stat)

            // The skills with the most supports are those that do the damage.
            .MaxBy(x => x.Sum(y => y.Weight))?.Key;
    }

    private static string? Get(GemInfo? gem) => gem switch
    {
        null => null,
        _ when gem.Tags.Contains("Minion") => "# to Level of all Minion Skills",

        // Auras and heralds help the damage, but their level hardly does.
        _ when gem.Kind != GemKind.Active => null,
        { Weapons.Count: > 0 } when gem.Tags.Contains("Projectile") => "# to Level of all Projectile Skills",
        { Weapons.Count: > 0 } when gem.Tags.Contains("Melee") => "# to Level of all Melee Skills",
        { Weapons.Count: > 0 } => "# to Level of all Attack Skills",
        _ when gem.Tags.Contains("Trap") => "# to Level of all Trap Skills",
        _ => "# to Level of all Spell Skills",
    };
}
