using Sidekick.Modules.Items.Shop.Prices;

namespace Sidekick.Modules.Items.Shop;

/// <summary>
/// Remembers where the player was in the shop, to be there again after a look at an offer or the game.
/// </summary>
public sealed class ShopPlace
{
    /// <summary>
    /// The last page of the shop.
    /// </summary>
    public string Tab { get; set; } = "list";

    /// <summary>
    /// The stage of the guide the shopping list is for, or null for the one of the character.
    /// </summary>
    public string? StageId { get; set; }

    /// <summary>
    /// The id of the offer that was tapped among the best upgrades, to show it first on the page of its slot.
    /// </summary>
    public string? OfferId { get; set; }

    /// <summary>
    /// What was searched for on the price page.
    /// </summary>
    public string Search { get; set; } = "";

    /// <summary>
    /// The kind of items on the price page.
    /// </summary>
    public MarketCategory Category { get; set; } = MarketCategory.All[0];

    /// <summary>
    /// The amount in the currency converter.
    /// </summary>
    public decimal Amount { get; set; } = 1;

    /// <summary>
    /// The currency to convert from.
    /// </summary>
    public string From { get; set; } = ShopRates.Divine;

    /// <summary>
    /// The currency to convert to.
    /// </summary>
    public string To { get; set; } = ShopRates.Exalted;
}
