using Sidekick.Modules.Items.Shop.Offers;

namespace Sidekick.Modules.Items.Shop.Saved;

/// <summary>
/// Something the player wants to look at again.
/// </summary>
public sealed record SavedItem
{
    /// <summary>
    /// Its id, the same for the same thing, so nothing is saved twice.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// What it is.
    /// </summary>
    public required SavedKind Kind { get; init; }

    /// <summary>
    /// The name to show.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// A second line, like the base type or the slot.
    /// </summary>
    public string? Detail { get; init; }

    /// <summary>
    /// The league it was saved in. The items of other leagues can't be bought.
    /// </summary>
    public string? League { get; init; }

    /// <summary>
    /// The item as the game copies it, only for offers.
    /// </summary>
    public string? Text { get; init; }

    /// <summary>
    /// The id of the item on the trade site, only for offers.
    /// </summary>
    public string? ListingId { get; init; }

    /// <summary>
    /// The seller, only for offers.
    /// </summary>
    public string? Seller { get; init; }

    /// <summary>
    /// The base type for the trade site.
    /// </summary>
    public string? BaseType { get; init; }

    /// <summary>
    /// The item level, only for offers.
    /// </summary>
    public int ItemLevel { get; init; }

    /// <summary>
    /// Whether it is a unique.
    /// </summary>
    public bool IsUnique { get; init; }

    /// <summary>
    /// The search, only for searches.
    /// </summary>
    public OfferSearch? Search { get; init; }

    /// <summary>
    /// When it was saved.
    /// </summary>
    public DateTimeOffset SavedAt { get; init; }

    /// <summary>
    /// The price then, as the seller wrote it.
    /// </summary>
    public decimal? Amount { get; init; }

    /// <summary>
    /// The currency of that price.
    /// </summary>
    public string? Currency { get; init; }

    /// <summary>
    /// The price then in Exalted Orbs.
    /// </summary>
    public decimal? Price { get; init; }

    /// <summary>
    /// The price then in Divine Orbs. Exalted Orbs lose their worth during a league, so this one is better to compare over days.
    /// </summary>
    public decimal? DivinePrice { get; init; }

    /// <summary>
    /// When it was checked last, or null.
    /// </summary>
    public DateTimeOffset? CheckedAt { get; init; }

    /// <summary>
    /// What the last check said.
    /// </summary>
    public SavedState State { get; init; }

    /// <summary>
    /// The price at the last check, as the seller wrote it.
    /// </summary>
    public decimal? LastAmount { get; init; }

    /// <summary>
    /// The currency of the price at the last check.
    /// </summary>
    public string? LastCurrency { get; init; }
}
