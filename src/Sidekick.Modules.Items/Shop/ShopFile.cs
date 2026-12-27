using Sidekick.Modules.Items.Shop.Saved;

namespace Sidekick.Modules.Items.Shop;

/// <summary>
/// What the shop remembers, as it is in its file.
/// </summary>
public sealed record ShopFile
{
    /// <summary>
    /// The currency the player has, or null when it was never typed in.
    /// </summary>
    public decimal? Money { get; init; }

    /// <summary>
    /// What that money is, by its id on the trade site.
    /// </summary>
    public string MoneyCurrency { get; init; } = Prices.ShopRates.Exalted;

    /// <summary>
    /// The currency the player wants to see prices in, by its id on the trade site, or null for the one players use for it.
    /// </summary>
    public string? ShownCurrency { get; init; }

    /// <summary>
    /// The things of the shopping lists the player says to have, by the id of the guide.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Owned { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>
    /// What searches found for rare items, by the league, the guide, the stage and the item.
    /// </summary>
    public IReadOnlyDictionary<string, FoundPrice> Found { get; init; } = new Dictionary<string, FoundPrice>();

    /// <summary>
    /// The saved offers, searches and prices, the last one first.
    /// </summary>
    public IReadOnlyList<SavedItem> Saved { get; init; } = [];

    /// <summary>
    /// The items the player may sell, the last one first.
    /// </summary>
    public IReadOnlyList<Sell.SellItem> Selling { get; init; } = [];
}
