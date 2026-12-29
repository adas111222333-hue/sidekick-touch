namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// What a full set is made for.
/// </summary>
public enum SetGoal
{
    /// <summary>
    /// Damage and toughness, each as important as the other.
    /// </summary>
    Balanced = 0,

    /// <summary>
    /// Mostly damage.
    /// </summary>
    Damage = 1,

    /// <summary>
    /// Mostly toughness: life, energy shield, evasion, armour, whatever the build gets the most out of.
    /// </summary>
    Toughness = 2,
}
