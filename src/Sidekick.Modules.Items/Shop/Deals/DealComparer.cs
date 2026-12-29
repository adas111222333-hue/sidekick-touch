using Sidekick.Apis.Poe.Trade;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Game;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Worth;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// Finds out what an item would sell for, by looking at what a buyer could take instead.
/// </summary>
/// <param name="tradeService">The trade site.</param>
/// <param name="queries">Writes the searches.</param>
internal sealed class DealComparer(IItemTradeService tradeService, DealQuery queries)
{
    /// <summary>
    /// The trade site gives out ten items at a time.
    /// </summary>
    public const int PageSize = 10;

    /// <summary>
    /// Gets how many searches it did.
    /// </summary>
    public int Searches { get; private set; }

    /// <summary>
    /// Looks for others that are nearly as good or better.
    /// </summary>
    /// <param name="reading">What makes the price of the item.</param>
    /// <param name="own">The item.</param>
    /// <param name="rates">What the currencies are worth.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    /// <returns>Null when there is too little to compare with.</returns>
    public async Task<DealComparison?> CompareAsync(WorthReading reading, TradeResult own, ShopRates rates, CancellationToken cancellationToken)
    {
        Searches++;
        var found = await tradeService.Search(queries.CreateComparison(reading), GameType.Poe2, cancellationToken: cancellationToken);
        var ids = (found.Result ?? []).Where(x => x != own.Id).Take(PageSize).ToList();
        if (found.Id == null || ids.Count == 0) return null;

        var others = await tradeService.GetResults(GameType.Poe2, found.Id, ids, cancellationToken);
        return DealComparison.Create(others.Where(x => x.Listing.Account.Name != own.Listing.Account.Name), found.Total - 1, rates);
    }
}
