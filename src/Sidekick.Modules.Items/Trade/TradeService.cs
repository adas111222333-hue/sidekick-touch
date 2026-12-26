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
        ItemTradeResult = null;
        TradeItems = [];
        Changed?.Invoke();
    }

    /// <summary>
    /// Searches the trade site for items like the given one.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="filters">What to look for.</param>
    /// <param name="searchAgain">Gets each result, and returns true to search once more after it changed the filters.</param>
    /// <returns>False when something else is shown by now.</returns>
    public async Task<bool> SearchItems(Item item, List<TradeFilter> filters, Func<TradeSearchResult, bool>? searchAgain = null)
    {
        var search = ++version;
        IsLoading = true;
        Clear();

        try
        {
            TradeSearchResult result;
            do
            {
                result = await itemTradeService.Search(item, filters);
                if (search != version) return false;
            } while (searchAgain?.Invoke(result) == true);

            ItemTradeResult = result;
        }
        finally
        {
            // Without this, the button would stay disabled after an error.
            if (search == version) IsLoading = false;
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
        catch (SidekickException e)
        {
            if (search != version) return;

            ResultError = e.Message;
        }

        IsLoading = false;
        Changed?.Invoke();
    }
}
