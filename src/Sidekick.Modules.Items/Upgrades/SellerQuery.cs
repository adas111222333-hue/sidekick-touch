using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Filters;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// Finds a single item again. The trade site has no address for one, but few sellers have two of the same base and item level.
/// </summary>
internal static class SellerQuery
{
    /// <summary>
    /// Creates the search, or returns null when the seller isn't known.
    /// </summary>
    /// <param name="offer">The item.</param>
    /// <param name="isUnique">Whether it is a unique.</param>
    /// <param name="status">Which sellers count.</param>
    public static Query? Create(TradeResult offer, bool isUnique, string status) => Create(offer.Listing.Account.Name, offer.Item.BaseType ?? offer.Item.TypeLine, isUnique ? offer.Item.Name : null, offer.Item.ItemLevel, status);

    /// <summary>
    /// Creates the search, or returns null when the seller isn't known.
    /// </summary>
    /// <param name="seller">The account of the seller.</param>
    /// <param name="type">The base type.</param>
    /// <param name="name">The name of a unique, or null.</param>
    /// <param name="itemLevel">The item level, or 0 when there is none.</param>
    /// <param name="status">Which sellers count.</param>
    public static Query? Create(string? seller, string? type, string? name, int itemLevel, string status)
    {
        if (string.IsNullOrEmpty(seller)) return null;

        var query = new Query
        {
            Type = type,
            Name = string.IsNullOrEmpty(name) ? null : name,
        };
        query.Status.Option = status;
        query.Filters.GetOrCreateTradeFilters().Filters.Account = new TextFilterValue(seller);
        if (itemLevel > 0)
        {
            query.Filters.GetOrCreateTypeFilters().Filters.ItemLevel = new StatFilterValue
            {
                Min = itemLevel,
                Max = itemLevel,
            };
        }

        return query;
    }
}
