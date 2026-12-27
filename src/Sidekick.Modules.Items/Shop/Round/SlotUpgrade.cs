using Sidekick.Builds.Models;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Round;

/// <summary>
/// What was found for one slot while looking for the best next upgrade.
/// </summary>
public sealed record SlotUpgrade
{
    /// <summary>
    /// The slot.
    /// </summary>
    public required GearSlot Slot { get; init; }

    /// <summary>
    /// What is worn there now, or null for an empty slot.
    /// </summary>
    public string? Worn { get; init; }

    /// <summary>
    /// The offers that are better than what is worn, the best for its price first.
    /// </summary>
    public IReadOnlyList<UpgradeOffer> Offers { get; init; } = [];

    /// <summary>
    /// How many points the worn item has, on the scale of the offers.
    /// </summary>
    public double WornScore { get; init; }

    /// <summary>
    /// How much the slot matters. The author's order counts, and the weapon without one.
    /// </summary>
    public double Weight { get; init; } = 1;

    /// <summary>
    /// The unique of the guide that costs more than the player has, so this is about rare items. Null when that is no problem.
    /// </summary>
    public string? TooExpensive { get; init; }

    /// <summary>
    /// Why nothing was found, or null.
    /// </summary>
    public string? Problem { get; init; }

    /// <summary>
    /// The offer that is best for its price, or null.
    /// </summary>
    public UpgradeOffer? Best => Offers.Count > 0 ? Offers[0] : null;

    /// <summary>
    /// How much better than the worn item an offer is. Worked out for the character when that is possible, else by its stats and the importance of the slot.
    /// </summary>
    /// <param name="offer">The offer.</param>
    public double GetGain(UpgradeOffer offer) => Math.Max(0, offer.Effect?.Worth ?? ((offer.Score - WornScore) * Weight));

    /// <summary>
    /// How much the best offer is worth its price, to compare the slots.
    /// </summary>
    public double Value => Best is { } best ? UpgradeRanker.GetValue(best, GetGain(best)) : double.MinValue;
}
