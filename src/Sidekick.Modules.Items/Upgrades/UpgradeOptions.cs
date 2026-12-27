using Sidekick.Builds.Advice;
using Sidekick.Game.Parser.Filters.Definitions;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// What the player chose for a slot. Everything that isn't chosen comes from the guide.
/// </summary>
public sealed class UpgradeOptions
{
    /// <summary>
    /// The choice for any rare item, for slots where the guide only knows a unique.
    /// </summary>
    public const string Rare = "rare";

    /// <summary>
    /// Which item of the guide is looked for by its title, or <see cref="Rare"/>. Null for the first one that fits the level.
    /// </summary>
    public string? Choice { get; set; }

    /// <summary>
    /// Whether corrupted items count: null for both, or only with or without.
    /// </summary>
    public bool? IsCorrupted { get; set; }

    /// <summary>
    /// The lowest item level, or null for any. Better stats can be crafted on a higher one.
    /// </summary>
    public int? MinimumItemLevel { get; set; }

    /// <summary>
    /// The least sockets for runes, or null for any.
    /// </summary>
    public int? MinimumSockets { get; set; }

    /// <summary>
    /// What the player can do without, although the build needs it.
    /// </summary>
    public HashSet<GearNeedKind> Ignored { get; set; } = [];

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
    /// Whether items are left out that take a resistance below the limit.
    /// </summary>
    public bool IsKeepingResistances { get; set; }

    /// <summary>
    /// The stats with another wish than usual, by their text.
    /// </summary>
    public Dictionary<string, UpgradeWish> Wishes { get; set; } = [];

    /// <summary>
    /// The least number of stats the items must have, by their text.
    /// </summary>
    public Dictionary<string, double> Minimums { get; set; } = [];

    /// <summary>
    /// Whether the player said that a resistance doesn't matter.
    /// </summary>
    /// <param name="resistance">Its name, e.g. "Fire".</param>
    public bool IsSkipped(string resistance) => Wishes.Any(x => x.Value == UpgradeWish.Skip && x.Key.EndsWith($"to {resistance} Resistance", StringComparison.OrdinalIgnoreCase));
}
