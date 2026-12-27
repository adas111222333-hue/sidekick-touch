using Sidekick.Apis.Poe.Trade;
using Sidekick.Builds.Items;
using Sidekick.Common.Exceptions;
using Sidekick.Game;
using Sidekick.Game.Parser.Filters.Definitions;
using Sidekick.Game.Providers;
using Sidekick.Modules.Items.Shop.Offers;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Saved;

/// <summary>
/// Saves offers, searches and prices, and looks at them again.
/// </summary>
/// <param name="tradeService">The trade site.</param>
/// <param name="finder">Runs saved searches.</param>
/// <param name="market">The usual prices.</param>
/// <param name="leagues">Knows the league.</param>
/// <param name="book">Keeps what was saved.</param>
public sealed class SavedChecker(IItemTradeService tradeService, OfferFinder finder, MarketPrices market, LeagueProvider leagues, ShopBook book)
{
    /// <summary>
    /// Prices move all the time. Less than this share is still the same price.
    /// </summary>
    private const decimal SmallDifference = 0.03m;

    /// <summary>
    /// Gets the id an offer is saved with.
    /// </summary>
    /// <param name="offer">The offer.</param>
    public static string GetId(UpgradeOffer offer) => $"offer:{offer.Result.Id}";

    /// <summary>
    /// Gets the id a search is saved with.
    /// </summary>
    /// <param name="search">The search.</param>
    public static string GetId(OfferSearch search) => $"search:{search.GetPage()}";

    /// <summary>
    /// Gets the id a usual price is saved with.
    /// </summary>
    /// <param name="entry">What has the price.</param>
    public static string GetId(MarketEntry entry) => $"price:{entry.Category.Type}:{entry.Id}";

    /// <summary>
    /// Saves an offer, or removes it when it is saved already.
    /// </summary>
    /// <param name="offer">The offer.</param>
    /// <param name="detail">What it is for, like the slot.</param>
    public async Task ToggleAsync(UpgradeOffer offer, string? detail)
    {
        if (book.RemoveSaved(GetId(offer))) return;

        var price = offer.Result.Listing.Price;
        book.Save(await StartAsync(price?.Amount, price?.Currency, new SavedItem
        {
            Id = GetId(offer),
            Kind = SavedKind.Offer,
            Name = offer.Item?.Name ?? offer.Result.Item.Name ?? offer.Result.Item.TypeLine ?? "Item",
            Detail = detail,
            Text = offer.Text,
            ListingId = offer.Result.Id,
            Seller = offer.Result.Listing.Account.Name,
            BaseType = offer.Result.Item.BaseType ?? offer.Result.Item.TypeLine,
            ItemLevel = offer.Result.Item.ItemLevel,
            IsUnique = offer.Item?.IsUnique == true,
        }));
    }

    /// <summary>
    /// Saves a search, or removes it when it is saved already.
    /// </summary>
    /// <param name="search">The search.</param>
    /// <param name="cheapest">The cheapest offer it found, or null.</param>
    public async Task ToggleAsync(OfferSearch search, UpgradeOffer? cheapest)
    {
        if (book.RemoveSaved(GetId(search))) return;

        var price = cheapest?.Result.Listing.Price;
        book.Save(await StartAsync(price?.Amount, price?.Currency, new SavedItem
        {
            Id = GetId(search),
            Kind = SavedKind.Search,
            Name = search.Title,
            Detail = search.Stats.Count > 0 ? string.Join(", ", search.Stats.Select(StatName.Get)) : null,
            BaseType = search.Type,
            IsUnique = search.IsUnique(),
            Search = search,
        }));
    }

    /// <summary>
    /// Saves a usual price, or removes it when it is saved already.
    /// </summary>
    /// <param name="entry">What has the price.</param>
    public async Task ToggleAsync(MarketEntry entry)
    {
        if (book.RemoveSaved(GetId(entry))) return;

        book.Save(await StartAsync(entry.Price, ShopRates.Exalted, new SavedItem
        {
            Id = GetId(entry),
            Kind = SavedKind.Price,
            Name = entry.Name,
            Detail = entry.Variant ?? entry.BaseType ?? entry.Category.Label,
            BaseType = entry.BaseType,
            IsUnique = !entry.Category.IsExchange && entry.Category.Type.StartsWith("Unique", StringComparison.Ordinal),
        }));
    }

    /// <summary>
    /// Looks at a saved thing again.
    /// </summary>
    /// <param name="item">The saved thing.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    /// <returns>What went wrong, or null.</returns>
    public async Task<string?> CheckAsync(SavedItem item, CancellationToken cancellationToken = default)
    {
        if (item.League != null && item.League != GetLeague()) return $"This is from the league {item.League}.";

        try
        {
            var (isFound, amount, currency) = item.Kind switch
            {
                SavedKind.Offer => await CheckOfferAsync(item, cancellationToken),
                SavedKind.Search => await CheckSearchAsync(item, cancellationToken),
                _ => await CheckPriceAsync(item, cancellationToken),
            };
            var rates = await market.GetRatesAsync(cancellationToken);

            // The player can have removed it while this was waiting.
            if (!book.IsSaved(item.Id)) return null;

            book.Save(item with
            {
                CheckedAt = DateTimeOffset.Now,
                State = isFound ? Compare(item, amount, currency, rates) : SavedState.Gone,
                LastAmount = amount,
                LastCurrency = currency,
            });
            return null;
        }
        catch (SidekickException e)
        {
            return string.Join(" ", new[] { e.Message, e.AdditionalInformation.FirstOrDefault() }.Where(x => !string.IsNullOrEmpty(x)));
        }
    }

    /// <summary>
    /// Compares the price of now with the one it was saved with.
    /// </summary>
    /// <param name="item">The saved thing.</param>
    /// <param name="amount">The price now.</param>
    /// <param name="currency">Its currency.</param>
    /// <param name="rates">What currencies are worth now.</param>
    public static SavedState Compare(SavedItem item, decimal? amount, string? currency, ShopRates rates)
    {
        if (amount is not { } now) return SavedState.Same;

        // A seller who didn't touch the price didn't change it, whatever the currency is worth by now.
        var (before, after) = item.Kind != SavedKind.Price && item.Currency == currency
            ? (item.Amount, now)
            : item.DivinePrice != null && rates.IsKnown
                ? (item.DivinePrice, rates.Convert(now, currency, ShopRates.Divine))
                : (item.Price, rates.Convert(now, currency, ShopRates.Exalted));
        if (before is not > 0 || after is not { } value) return SavedState.Same;

        return (value / before.Value) switch
        {
            < 1 - SmallDifference => SavedState.Cheaper,
            > 1 + SmallDifference => SavedState.Dearer,
            _ => SavedState.Same,
        };
    }

    /// <summary>
    /// An offer can't be asked for by its id alone, so this looks through what the seller has like it. That counts sellers who are away too.
    /// </summary>
    private async Task<(bool IsFound, decimal? Amount, string? Currency)> CheckOfferAsync(SavedItem item, CancellationToken cancellationToken)
    {
        if (SellerQuery.Create(item.Seller, item.BaseType, item.IsUnique ? item.Name : null, item.ItemLevel, PlayerStatusFilterFactory.Any) is not { } query) throw new SidekickException("The seller of this item isn't known.");

        var result = await tradeService.Search(query, GameType.Poe2, cancellationToken: cancellationToken);
        if (result.Id == null || item.ListingId == null || result.Result?.Contains(item.ListingId) != true) return (false, null, null);

        var price = (await tradeService.GetResults(GameType.Poe2, result.Id, [item.ListingId], cancellationToken)).FirstOrDefault()?.Listing.Price;
        return (true, price?.Amount, price?.Currency);
    }

    private async Task<(bool IsFound, decimal? Amount, string? Currency)> CheckSearchAsync(SavedItem item, CancellationToken cancellationToken)
    {
        var result = await finder.FindAsync(item.Search!, cancellationToken);
        if (result.Problem != null) throw new SidekickException(result.Problem);

        var price = result.Offers.OrderBy(x => x.Price ?? double.MaxValue).FirstOrDefault()?.Result.Listing.Price;
        return (price != null, price?.Amount, price?.Currency);
    }

    private async Task<(bool IsFound, decimal? Amount, string? Currency)> CheckPriceAsync(SavedItem item, CancellationToken cancellationToken)
    {
        var parts = item.Id.Split(':', 3);
        var category = MarketCategory.All.FirstOrDefault(x => x.Type == parts[1]);
        var entry = category == null ? null : (await market.GetAsync(category, cancellationToken)).FirstOrDefault(x => x.Id == parts[2]);
        return entry?.Price is { } price ? (true, price, ShopRates.Exalted) : throw new SidekickException("poe.ninja has no price for it right now.");
    }

    private async Task<SavedItem> StartAsync(decimal? amount, string? currency, SavedItem item)
    {
        var rates = await market.GetRatesAsync();
        return item with
        {
            League = GetLeague(),
            SavedAt = DateTimeOffset.Now,
            Amount = amount,
            Currency = currency,
            Price = amount is { } price ? rates.Convert(price, currency, ShopRates.Exalted) : null,
            DivinePrice = amount is { } divine ? rates.Convert(divine, currency, ShopRates.Divine) : null,
        };
    }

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
}
