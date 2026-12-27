namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// What comes first in a list of upgrades.
/// </summary>
public enum UpgradeSort
{
    /// <summary>
    /// The most for the money.
    /// </summary>
    Value,

    /// <summary>
    /// The best stats, at any price within the budget.
    /// </summary>
    Best,

    /// <summary>
    /// The lowest price.
    /// </summary>
    Cheapest,

    /// <summary>
    /// The most damage for the character.
    /// </summary>
    Damage,

    /// <summary>
    /// What lets the character survive the most.
    /// </summary>
    Toughness,
}
