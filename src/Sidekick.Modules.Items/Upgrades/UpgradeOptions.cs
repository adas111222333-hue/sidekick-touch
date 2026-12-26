using Sidekick.Game.Parser.Filters.Definitions;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// What the player chose for a slot. Everything that isn't chosen comes from the guide.
/// </summary>
public sealed class UpgradeOptions
{
    /// <summary>
    /// What comes first.
    /// </summary>
    public UpgradeSort Sort { get; set; }

    /// <summary>
    /// Which sellers count, in the words of the trade site.
    /// </summary>
    public string Status { get; set; } = PlayerStatusFilterFactory.Securable;

    /// <summary>
    /// Whether only items are shown that the character can wear at its level.
    /// </summary>
    public bool IsWearableNow { get; set; } = true;

    /// <summary>
    /// Whether items that are worse than the worn one are left out.
    /// </summary>
    public bool IsBetterOnly { get; set; } = true;

    /// <summary>
    /// The stats with another wish than usual, by their text.
    /// </summary>
    public Dictionary<string, UpgradeWish> Wishes { get; set; } = [];

    /// <summary>
    /// The least number of stats the items must have, by their text.
    /// </summary>
    public Dictionary<string, double> Minimums { get; set; } = [];
}
