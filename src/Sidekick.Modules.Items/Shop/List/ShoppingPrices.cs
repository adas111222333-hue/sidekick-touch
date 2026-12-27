using Sidekick.Builds.Advice;
using Sidekick.Common.Settings;
using Sidekick.Game.Providers;
using Sidekick.Modules.Items.Shop.Offers;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.List;

/// <summary>
/// Finds prices for the things of a shopping list that have no usual price, with a search on the trade site.
/// </summary>
/// <param name="upgrades">Looks for gear.</param>
/// <param name="offers">Looks for everything else.</param>
/// <param name="settings">Has what the player chose for each slot.</param>
/// <param name="leagues">Knows the league.</param>
/// <param name="book">Keeps the prices.</param>
public sealed class ShoppingPrices(UpgradeFinder upgrades, OfferFinder offers, ISettingsService settings, LeagueProvider leagues, ShopBook book)
{
    /// <summary>
    /// The cheapest one is often a mistake or sold already, so the price is the one of the next.
    /// </summary>
    private const int UsualPlace = 2;

    /// <summary>
    /// Gets the price a search found before, or null when there was none lately.
    /// </summary>
    /// <param name="advice">The guide and its stage.</param>
    /// <param name="item">The thing on the list.</param>
    public FoundPrice? Get(BuildAdvice advice, ShoppingItem item) => GetLeague() is { } league ? book.GetFound(GetKey(league, advice, item)) : null;

    /// <summary>
    /// Gets the page that shows the offers for a thing on the list.
    /// </summary>
    /// <param name="item">The thing.</param>
    public static string GetPage(ShoppingItem item) => item.Slot is { } slot && UpgradeFinder.CanFind(slot) ? $"/upgrade/{slot}/shop" : CreateSearch(item).GetPage();

    /// <summary>
    /// Finds the price of a thing and remembers it.
    /// </summary>
    /// <param name="advice">The guide and its stage.</param>
    /// <param name="item">The thing.</param>
    /// <param name="budget">The highest price in Exalted Orbs, or null for any.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    /// <returns>What went wrong, or null.</returns>
    public async Task<string?> FindAsync(BuildAdvice advice, ShoppingItem item, int? budget, CancellationToken cancellationToken)
    {
        if (GetLeague() is not { } league) return "Choose a league in the settings first.";

        decimal? price;
        UpgradeResult result;
        if (item.Slot is { } slot && UpgradeFinder.CanFind(slot))
        {
            var options = (await settings.GetObjectAsync<Dictionary<string, UpgradeOptions>>(TouchSettingKeys.UpgradeOptions))?.GetValueOrDefault(slot.ToString()) ?? new UpgradeOptions();
            result = await upgrades.FindAsync(slot, budget, options, advice, cancellationToken);
            var better = result.Offers.Where(x => x.IsBetter != false).ToList();
            price = (decimal?)UpgradeRanker.Sort(better.Count > 0 ? better : result.Offers, UpgradeSort.Value).FirstOrDefault()?.Price;
        }
        else
        {
            result = await offers.FindAsync(CreateSearch(item) with { MaxPrice = budget }, cancellationToken);
            var prices = result.Offers.Where(x => x.Price != null).OrderBy(x => x.Price).ToList();
            price = prices.Count == 0 ? null : (decimal?)prices[Math.Min(UsualPlace, prices.Count - 1)].Price;
        }

        if (result.Problem != null) return result.Problem;
        if (price == null) return $"Nothing on sale for {(item.Slot == null ? item.Name : item.Place)}{(budget == null ? "" : " with your money")}.";

        // The player can have changed the league while the search waited.
        if (GetLeague() == league) book.SetFound(GetKey(league, advice, item), new FoundPrice(price, result.Total, DateTimeOffset.Now));
        return null;
    }

    private static string GetKey(string league, BuildAdvice advice, ShoppingItem item) => $"{league}|{advice.Guide.Id}|{advice.Stage.Id}|{item.Key}";

    private string? GetLeague()
    {
        try
        {
            return leagues.Current.Id;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Creates the search for a thing that doesn't go in a gear slot.
    /// </summary>
    private static OfferSearch CreateSearch(ShoppingItem item) => new()
    {
        Title = item.Name,
        Name = item.IsUnique ? item.Name : null,
        Type = item.Kind is ShoppingKind.Lineage or ShoppingKind.Rune or ShoppingKind.Emotion or ShoppingKind.Uncut ? item.Name : item.BaseType,
        ItemClass = item.Kind switch
        {
            ShoppingKind.Rune or ShoppingKind.Emotion or ShoppingKind.Uncut => OfferSearch.ExchangeClass,
            _ => item.ItemClass,
        },
        Stats = item.IsUnique ? [] : item.Stats,
    };
}
