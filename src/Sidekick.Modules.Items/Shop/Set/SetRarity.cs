namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// How much the player wants items with increased rarity, which let better things drop.
/// </summary>
public enum SetRarity
{
    /// <summary>
    /// It doesn't matter.
    /// </summary>
    None = 0,

    /// <summary>
    /// Nice to have: 25% are worth about as much as 10% damage.
    /// </summary>
    Some = 1,

    /// <summary>
    /// A set to farm with, also when it costs damage or life.
    /// </summary>
    Lots = 2,
}
