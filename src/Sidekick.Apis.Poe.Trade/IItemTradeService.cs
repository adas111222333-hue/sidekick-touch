using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Game;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Trade.Requests;
namespace Sidekick.Apis.Poe.Trade;

public interface IItemTradeService
{
    Task<TradeSearchResult> Search(Item item, List<TradeFilter>? filters = null);

    /// <summary>
    /// Searches without an item to compare with.
    /// </summary>
    /// <param name="query">What to look for.</param>
    /// <param name="game">The game.</param>
    /// <param name="sort">How to sort, or null for the cheapest first.</param>
    /// <param name="cancellationToken">Cancels the search, also while it waits for the limits of the trade site.</param>
    Task<TradeSearchResult> Search(Query query, GameType game, Dictionary<string, string>? sort = null, CancellationToken cancellationToken = default);

    Task<List<TradeResult>> GetResults(GameType game, string queryId, List<string> ids, CancellationToken cancellationToken = default);

    Task<Uri> GetTradeUri(GameType game, string queryId);

    /// <summary>
    /// Gets a link that starts a search on the trade site, in the player's own browser and with the sign-in there.
    /// </summary>
    /// <param name="query">What to look for.</param>
    /// <param name="game">The game.</param>
    /// <param name="sort">How to sort, or null for the cheapest first.</param>
    Uri GetSearchUri(Query query, GameType game, Dictionary<string, string>? sort = null);
}
