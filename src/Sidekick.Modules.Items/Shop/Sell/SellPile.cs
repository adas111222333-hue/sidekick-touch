using Sidekick.Modules.Builds;
using Sidekick.Modules.Items.Shop.Prices;

namespace Sidekick.Modules.Items.Shop.Sell;

/// <summary>
/// The items the player wants to know the worth of, all at once. It stays until the player clears it.
/// </summary>
/// <param name="book">Remembers it after a restart.</param>
/// <param name="pricer">Knows what items are worth.</param>
/// <param name="market">Knows the currencies.</param>
public sealed class SellPile(ShopBook book, SellPricer pricer, MarketPrices market) : IItemCollector
{
    /// <summary>
    /// More than a stash tab of these would only make the page slow.
    /// </summary>
    private const int MostItems = 150;

    /// <summary>
    /// Gets the items, the last one first.
    /// </summary>
    public IReadOnlyList<SellItem> All => book.Current.Selling;

    /// <inheritdoc/>
    public string Items => "each item you may sell";

    /// <inheritdoc/>
    public string Page => "/money/sell";

    /// <inheritdoc/>
    public async Task<string> AddAsync(string text)
    {
        if (All.Any(x => x.Text == text)) return "One just like it is on the pile already";
        if (All.Count >= MostItems) return $"The pile is full with {MostItems} items";
        if (await Task.Run(() => pricer.ReadAsync(text)) is not { } item) return "I don't know this item";

        book.SetSelling(items => items.Any(x => x.Text == text) ? items : [item, .. items]);
        var count = All.Count == 1 ? "1 item" : $"{All.Count} items";
        return $"{item.Name}: {await DescribeAsync(item)} · {count} so far";
    }

    /// <summary>
    /// Changes an item that is still on the pile.
    /// </summary>
    /// <param name="item">The item with its new price.</param>
    public void Update(SellItem item) => book.SetSelling(items => items.Select(x => x.Text == item.Text ? item : x).ToList());

    /// <summary>
    /// Takes an item off the pile.
    /// </summary>
    /// <param name="item">The item.</param>
    public void Remove(SellItem item) => book.SetSelling(items => items.Where(x => x.Text != item.Text).ToList());

    /// <summary>
    /// Forgets everything.
    /// </summary>
    public void Clear() => book.SetSelling(_ => []);

    private async Task<string> DescribeAsync(SellItem item) => item.State switch
    {
        SellState.Usual when item.Worth is { } worth => $"about {(await market.GetRatesAsync()).Describe(worth)}",
        SellState.Open => "worth a search",
        SellState.Junk => "probably junk",
        _ => "no price known",
    };
}
