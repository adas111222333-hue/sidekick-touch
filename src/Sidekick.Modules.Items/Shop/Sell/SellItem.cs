namespace Sidekick.Modules.Items.Shop.Sell;

/// <summary>
/// An item the player thinks about selling.
/// </summary>
public sealed record SellItem
{
    /// <summary>
    /// The text the game copied. It is also what tells two items apart.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Its name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Its base type in English.
    /// </summary>
    public string? BaseType { get; init; }

    /// <summary>
    /// The rarity, e.g. "Rare".
    /// </summary>
    public string Rarity { get; init; } = "";

    /// <summary>
    /// How many are in the stack.
    /// </summary>
    public int Count { get; init; } = 1;

    /// <summary>
    /// What is known about its price.
    /// </summary>
    public SellState State { get; init; }

    /// <summary>
    /// The price of one in Exalted Orbs, or null.
    /// </summary>
    public decimal? Price { get; init; }

    /// <summary>
    /// What a few of the cheapest cost at most, in Exalted Orbs, or null when it is the same.
    /// </summary>
    public decimal? UpTo { get; init; }

    /// <summary>
    /// What to know about the price, or null.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// What to do with it when nobody buys it.
    /// </summary>
    public string Scrap { get; init; } = QuickPrice.ScrapAdvice.Vendor;

    /// <summary>
    /// What all of them are worth in Exalted Orbs.
    /// </summary>
    public decimal? Worth => Price * Count;
}
