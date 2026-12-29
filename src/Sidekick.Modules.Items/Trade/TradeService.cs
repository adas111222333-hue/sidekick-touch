using Sidekick.Apis.Poe.Trade;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Common.Exceptions;
using Sidekick.Game;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
namespace Sidekick.Modules.Items.Trade;

public class TradeService
(
    IItemTradeService itemTradeService
)
{
    public event Action? Changed;

    public bool IsLoading { get; private set; }

    public string? ResultError { get; private set; }

    public TradeSearchResult? ItemTradeResult { get; private set; }

    public List<Apis.Poe.Trade.Results.TradeResult> TradeItems { get; private set; } = [];

    /// <summary>
    /// Why the last search failed, or null.
    /// </summary>
    public string? SearchError { get; private set; }

    /// <summary>
    /// Shows why a search failed next to the item. An error page would take the item away from the player.
    /// </summary>
    /// <param name="message">What to tell the player.</param>
    public void ShowSearchError(string message)
    {
        SearchError = message;
        Changed?.Invoke();
    }

    /// <summary>
    /// Changes with every item and search, so an answer that comes too late isn't shown for another item.
    /// </summary>
    private int version;

    public void Init()
    {
        version++;
        IsLoading = false;
        Clear();
    }

    public void Clear()
    {
        ResultError = null;
        SearchError = null;
        ItemTradeResult = null;
        TradeItems = [];
        Changed?.Invoke();
    }

    /// <summary>
    /// Shows items that were found already, for example by the price check.
    /// </summary>
    /// <param name="result">The search.</param>
    /// <param name="items">The first items of it.</param>
    public void Show(TradeSearchResult? result, IEnumerable<Apis.Poe.Trade.Results.TradeResult> items)
    {
        version++;
        IsLoading = false;
        ResultError = null;
        SearchError = null;
        ItemTradeResult = result;
        TradeItems = [.. items];
        Changed?.Invoke();
    }

    /// <summary>
    /// Searches the trade site for items like the given one.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="filters">What to look for.</param>
    /// <returns>False when something else is shown by now.</returns>
    public async Task<bool> SearchItems(Item item, List<TradeFilter> filters)
    {
        var search = ++version;
        IsLoading = true;
        Clear();

        try
        {
            var result = await itemTradeService.Search(item, filters);
            if (search != version) return false;

            ItemTradeResult = result;
        }
        finally
        {
            // Without this, the button would stay disabled after an error, and the page would say forever that it is loading.
            if (search == version)
            {
                IsLoading = false;
                if (ItemTradeResult == null) Changed?.Invoke();
            }
        }

        await LoadMoreItems(item.Game);
        if (search != version) return false;

        Changed?.Invoke();
        return true;
    }

    public async Task LoadMoreItems(GameType game)
    {
        if (IsLoading || ItemTradeResult?.Result == null || ItemTradeResult?.Id == null)
        {
            return;
        }

        var ids = ItemTradeResult.Result.Skip(TradeItems.Count).Take(10).ToList();
        if (ids.Count == 0)
        {
            return;
        }

        var search = version;
        IsLoading = true;
        ResultError = null;
        Changed?.Invoke();

        try
        {
            var result = await itemTradeService.GetResults(game, ItemTradeResult.Id, ids);
            if (search != version) return;

            TradeItems.AddRange(result);
        }
        catch (Exception e)
        {
            if (search != version) return;

            // Any other error would leave the list loading forever.
            ResultError = e is SidekickException ? e.Message : "The rest of the items could not be loaded.";
        }

        IsLoading = false;
        Changed?.Invoke();
    }
}
