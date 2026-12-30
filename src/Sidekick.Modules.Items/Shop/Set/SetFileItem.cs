using Sidekick.Apis.Poe.Trade.Models;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Builds.Items;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// An item in the file of a full set. Of the offer it only has what is needed to find it again.
/// </summary>
/// <param name="Id">Says which one it is.</param>
/// <param name="Item">The item.</param>
/// <param name="Price">What it costs in Exalted Orbs.</param>
/// <param name="Score">How much of what the guide wants it has.</param>
/// <param name="SeenAt">When it was on sale for sure.</param>
public sealed record SetFileItem(string Id, CopiedItem Item, double Price, double Score, DateTimeOffset SeenAt)
{
    /// <summary>
    /// The item as the game copies it.
    /// </summary>
    public string Text { get; init; } = "";

    /// <summary>
    /// Whether it is a unique that the guide doesn't name.
    /// </summary>
    public bool IsExtra { get; init; }

    /// <summary>
    /// Whether the player bought it.
    /// </summary>
    public bool IsBought { get; init; }

    /// <summary>
    /// The id on the trade site, or null for an item of the player.
    /// </summary>
    public string? ListingId { get; init; }

    /// <summary>
    /// The account of the seller.
    /// </summary>
    public string? Seller { get; init; }

    /// <summary>
    /// The name on the trade site.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// The base type on the trade site.
    /// </summary>
    public string? BaseType { get; init; }

    /// <summary>
    /// The item level.
    /// </summary>
    public int ItemLevel { get; init; }

    /// <summary>
    /// The price of the seller.
    /// </summary>
    public decimal Amount { get; init; }

    /// <summary>
    /// The currency of the seller.
    /// </summary>
    public string? Currency { get; init; }

    /// <summary>
    /// Creates it from an item.
    /// </summary>
    /// <param name="item">The item.</param>
    public static SetFileItem From(SetItem item) => new(item.Id, item.Item, item.Price, item.Score, item.SeenAt)
    {
        Text = item.Text,
        IsExtra = item.IsExtra,
        IsBought = item.IsBought,
        ListingId = item.Offer?.Result.Id,
        Seller = item.Offer?.Result.Listing.Account.Name,
        Name = item.Offer?.Result.Item.Name,
        BaseType = item.Offer?.Result.Item.BaseType ?? item.Offer?.Result.Item.TypeLine,
        ItemLevel = item.Offer?.Result.Item.ItemLevel ?? 0,
        Amount = item.Offer?.Result.Listing.Price?.Amount ?? 0,
        Currency = item.Offer?.Result.Listing.Price?.Currency,
    };

    /// <summary>
    /// Gets the item again.
    /// </summary>
    public SetItem ToItem()
    {
        var offer = ListingId == null ? null : new UpgradeOffer(
            new TradeResult
            {
                Id = ListingId,
                Listing = new Listing { Account = new Account { Name = Seller }, Price = new Price { Amount = Amount, Currency = Currency } },
                Item = new ApiItem { Name = Name, BaseType = BaseType, TypeLine = BaseType, ItemLevel = ItemLevel },
            },
            Text,
            Item,
            null,
            Price,
            Score);
        return new SetItem(Id, Text, Item, Price, Score, offer) { SeenAt = SeenAt, IsExtra = IsExtra, IsBought = IsBought };
    }
}
