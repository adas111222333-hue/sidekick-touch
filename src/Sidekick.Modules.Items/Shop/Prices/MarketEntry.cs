namespace Sidekick.Modules.Items.Shop.Prices;

/// <summary>
/// Something that can be bought, with what poe.ninja knows about its price.
/// </summary>
public sealed record MarketEntry
{
    /// <summary>
    /// Its id on poe.ninja, e.g. "headhunter-heavy-belt".
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Its name in English.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// What kind of item it is.
    /// </summary>
    public required MarketCategory Category { get; init; }

    /// <summary>
    /// The id on the trade site, only for what the Currency Exchange trades.
    /// </summary>
    public string? TradeId { get; init; }

    /// <summary>
    /// The base type of a unique.
    /// </summary>
    public string? BaseType { get; init; }

    /// <summary>
    /// What makes it different from others with the same name, or null.
    /// </summary>
    public string? Variant { get; init; }

    /// <summary>
    /// Whether the price is for a corrupted one.
    /// </summary>
    public bool IsCorrupted { get; init; }

    /// <summary>
    /// The price in Exalted Orbs, or null when it isn't known.
    /// </summary>
    public decimal? Price { get; init; }

    /// <summary>
    /// How many are on sale, or null for what the Currency Exchange trades.
    /// </summary>
    public int? Listed { get; init; }

    /// <summary>
    /// About how many were traded lately, or null when it isn't known.
    /// </summary>
    public decimal? Traded { get; init; }

    /// <summary>
    /// How much the price changed in the last seven days in percent, or null.
    /// </summary>
    public decimal? Change { get; init; }

    /// <summary>
    /// The changes of the last days in percent, the oldest first. Null for days without a price.
    /// </summary>
    public IReadOnlyList<decimal?> Days { get; init; } = [];

    /// <summary>
    /// The currency it is traded against the most, by its id on the trade site.
    /// </summary>
    public string? MainCurrency { get; init; }

    /// <summary>
    /// How many of it one of the <see cref="MainCurrency"/> buys.
    /// </summary>
    public decimal? MainRate { get; init; }

    /// <summary>
    /// When the price was loaded.
    /// </summary>
    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>
    /// Whether so few are on sale that the price is only what somebody hopes for.
    /// </summary>
    public bool IsUncertain => Listed is < FewListed;

    private const int FewListed = 5;
}
