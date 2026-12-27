using Sidekick.Apis.PoeNinja.Exchange.Models;
using Sidekick.Apis.PoeNinja.Stash.Models;

namespace Sidekick.Modules.Items.Shop.Prices;

/// <summary>
/// Reads the overviews of poe.ninja.
/// </summary>
public static class MarketReader
{
    /// <summary>
    /// Reads what the currencies are worth.
    /// </summary>
    /// <param name="overview">The overview of the currencies.</param>
    public static ShopRates ReadRates(ApiExchangeOverview? overview)
    {
        if (overview == null || GetExaltedRate(overview.Core) is not { } rate) return ShopRates.Unknown;

        var values = new Dictionary<string, decimal>();
        foreach (var line in overview.Lines.Where(x => x is { Id: not null, PrimaryValue: > 0 })) values[line.Id!] = line.PrimaryValue * rate;

        // The main currencies can be missing in the list, and then only the head of the overview has them.
        foreach (var (currency, amount) in overview.Core!.Rates.Where(x => x.Value > 0)) values.TryAdd(currency, rate / amount);
        values.TryAdd(overview.Core.Primary!, rate);
        values[ShopRates.Exalted] = 1;
        return new ShopRates(values, overview.LastUpdated);
    }

    /// <summary>
    /// Reads the prices of what the Currency Exchange trades.
    /// </summary>
    /// <param name="category">The kind of items.</param>
    /// <param name="overview">Its overview.</param>
    /// <param name="names">The ids on poe.ninja and the names, by the id on the trade site.</param>
    public static List<MarketEntry> ReadExchange(MarketCategory category, ApiExchangeOverview overview, IReadOnlyDictionary<string, (string Id, string Name)> names)
    {
        var rate = GetExaltedRate(overview.Core);
        var items = overview.Items.Concat(overview.Core?.Items ?? []).Where(x => x is { Id: not null, Name: not null }).GroupBy(x => x.Id!).ToDictionary(x => x.Key, x => x.First());
        var result = new List<MarketEntry>();
        foreach (var line in overview.Lines.Where(x => x.Id != null))
        {
            var item = items.GetValueOrDefault(line.Id!);
            var isKnown = names.TryGetValue(line.Id!, out var known);
            if ((item?.Name ?? (isKnown ? known.Name : null)) is not { } name) continue;

            result.Add(new MarketEntry
            {
                Id = isKnown ? known.Id : item?.DetailsId ?? line.Id!,
                Name = name,
                Category = category,
                TradeId = line.Id,
                Price = line.PrimaryValue > 0 ? line.PrimaryValue * rate : null,
                Traded = line is { PrimaryValue: > 0, VolumePrimaryValue: > 0 } ? line.VolumePrimaryValue / line.PrimaryValue : null,
                Change = GetChange(line.Sparkline),
                Days = line.Sparkline?.Data ?? [],
                MainCurrency = line.MaxVolumeRate > 0 && line.MaxVolumeCurrency != line.Id ? line.MaxVolumeCurrency : null,
                MainRate = line.MaxVolumeRate > 0 ? line.MaxVolumeRate : null,
                UpdatedAt = overview.LastUpdated,
            });
        }

        return result;
    }

    /// <summary>
    /// Reads the prices of single items.
    /// </summary>
    /// <param name="category">The kind of items.</param>
    /// <param name="overview">Its overview.</param>
    /// <param name="rates">What currencies are worth, for prices that are only there in another one.</param>
    public static List<MarketEntry> ReadStash(MarketCategory category, ApiStashOverview overview, ShopRates rates) => overview.Lines
        .Where(x => x is { DetailsId: not null, Name: not null } or { DetailsId: not null, BaseType: not null })
        .Select(x => new MarketEntry
        {
            Id = x.DetailsId!,
            Name = x.Name ?? x.BaseType!,
            BaseType = x.BaseType,
            Category = category,
            Variant = string.IsNullOrWhiteSpace(x.Variant) ? null : x.Variant.Trim(' ', ','),
            IsCorrupted = x.Corrupted == true,
            Price = x.ExaltedValue > 0 ? x.ExaltedValue : x.DivineValue > 0 ? rates.Convert(x.DivineValue, ShopRates.Divine, ShopRates.Exalted) : x.ChaosValue > 0 ? rates.Convert(x.ChaosValue, ShopRates.Chaos, ShopRates.Exalted) : null,
            Listed = x.ListingCount,
            Change = GetChange(x.SparkLine),
            Days = x.SparkLine?.Data ?? [],
            UpdatedAt = overview.LastUpdated,
        })
        .ToList();

    /// <summary>
    /// How many Exalted Orbs the main currency of an overview is worth, which all its prices are in.
    /// </summary>
    private static decimal? GetExaltedRate(ApiExchangeCore? core) => core?.Primary switch
    {
        null => null,
        ShopRates.Exalted => 1,
        _ => core.Rates.TryGetValue(ShopRates.Exalted, out var rate) && rate > 0 ? rate : null,
    };

    /// <summary>
    /// A single day says nothing about where a price goes.
    /// </summary>
    private static decimal? GetChange(ApiSparkline? sparkline) => sparkline?.Data.Count(x => x != null) > 1 ? sparkline.TotalChange : null;
}
