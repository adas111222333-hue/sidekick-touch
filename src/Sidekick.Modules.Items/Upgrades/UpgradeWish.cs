namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// How much the player wants a stat.
/// </summary>
public enum UpgradeWish
{
    /// <summary>
    /// It doesn't matter.
    /// </summary>
    Skip,

    /// <summary>
    /// The more the better, but an item without it is fine.
    /// </summary>
    Nice,

    /// <summary>
    /// Only items that have it.
    /// </summary>
    Must,
}
