using System.Collections.Concurrent;
using Sidekick.Apis.PoeNinja.Overviews;
using Sidekick.Common.Settings;
using Sidekick.Game;
using Sidekick.Game.Providers;

namespace Sidekick.Modules.Items.Shop.Prices;

/// <summary>
/// Knows what things cost, without a search on the trade site. The prices are those of poe.ninja and only loaded for the kinds of items somebody asks for.
/// </summary>
/// <param name="overviews">The prices of poe.ninja.</param>
/// <param name="ninja">Everything poe.ninja has prices for.</param>
/// <param name="definitions">The pictures and the names in the language of the game.</param>
/// <param name="settings">Knows the game.</param>
public sealed class MarketPrices(INinjaOverviewProvider overviews, NinjaProvider ninja, ItemDefinitionProvider definitions, ISettingsService settings)
{
    private const string CurrencyType = "Currency";

    /// <summary>
    /// More than this many kinds at once is more than a word can mean, and poe.ninja shouldn't be asked for everything.
    /// </summary>
    private const int MostKinds = 6;

    private readonly ConcurrentDictionary<string, (object Source, IReadOnlyList<MarketEntry> Entries)> read = new();

    private Remembered<IReadOnlyList<KnownItem>>? known;

    private Remembered<IReadOnlyDictionary<string, string>>? images;

    /// <summary>
    /// Whether the player plays Path of Exile 2, which is the only game this is made for.
    /// </summary>
    public async Task<bool> IsSupportedAsync() => await settings.GetGameAsync() == GameType.Poe2;

    /// <summary>
    /// Gets what the currencies are worth.
    /// </summary>
    /// <param name="cancellationToken">Stops waiting for it.</param>
    public async Task<ShopRates> GetRatesAsync(CancellationToken cancellationToken = default) => MarketReader.ReadRates(await overviews.GetExchangeAsync(CurrencyType, cancellationToken));

    /// <summary>
    /// Gets all items of a kind with their prices.
    /// </summary>
    /// <param name="category">The kind.</param>
    /// <param name="cancellationToken">Stops waiting for it.</param>
    /// <returns>The items, or an empty list when there are no prices.</returns>
    public async Task<IReadOnlyList<MarketEntry>> GetAsync(MarketCategory category, CancellationToken cancellationToken = default)
    {
        if (category.IsExchange)
        {
            var overview = await overviews.GetExchangeAsync(category.Type, cancellationToken);
            return overview == null ? [] : Read(category, overview, overview.LastUpdated, () => MarketReader.ReadExchange(category, overview, GetTradeNames(category)));
        }

        var stash = await overviews.GetStashAsync(category.Type, cancellationToken);
        if (stash == null) return [];

        var rates = await GetRatesAsync(cancellationToken);
        return Read(category, stash, stash.LastUpdated, () => MarketReader.ReadStash(category, stash, rates));
    }

    /// <summary>
    /// Gets the prices of items by their names.
    /// </summary>
    /// <param name="names">The names in English.</param>
    /// <param name="cancellationToken">Stops waiting for it.</param>
    /// <returns>The items poe.ninja has, by their name. Those without a price are left out.</returns>
    public async Task<IReadOnlyDictionary<string, MarketEntry>> FindAsync(IEnumerable<string> names, CancellationToken cancellationToken = default)
    {
        var wanted = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<string, MarketEntry>(StringComparer.OrdinalIgnoreCase);
        var kinds = GetKnown().Where(x => wanted.Contains(x.Name)).Select(x => x.Category).Distinct().ToList();

        // One after the other, so opening a page doesn't throw a dozen requests at poe.ninja.
        foreach (var kind in kinds)
        {
            foreach (var group in (await GetAsync(kind, cancellationToken)).Where(x => x.Price != null && wanted.Contains(x.Name)).GroupBy(x => x.Name))
            {
                // Some uniques come on more than one base. The cheapest one does the job, a corrupted one only when there is no other.
                result.TryAdd(group.Key, group.OrderBy(x => x.IsCorrupted).ThenBy(x => x.Price).First());
            }
        }

        return result;
    }

    /// <summary>
    /// Whether poe.ninja has prices for something with this name.
    /// </summary>
    /// <param name="name">The name in English.</param>
    public bool Knows(string name) => GetKnown().Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Looks for items by a part of their name.
    /// </summary>
    /// <param name="search">Words of the name, in English or the language of the game.</param>
    /// <param name="most">How many items are enough.</param>
    /// <param name="cancellationToken">Stops waiting for it.</param>
    /// <returns>The items, also those without a price.</returns>
    public async Task<IReadOnlyList<MarketEntry>> SearchAsync(string search, int most, CancellationToken cancellationToken = default)
    {
        var words = search.Split([' ', '\''], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Sum(x => x.Length) < 2) return [];

        var found = GetKnown()
            .Select(x => (Item: x, Name: x.LocalName != null && IsMatch(x.LocalName) ? x.LocalName : IsMatch(x.Name) ? x.Name : null))
            .Where(x => x.Name != null)

            // A name that starts with it is what somebody types first. "Chaos" is the Chaos Orb and not one of all the runes against it.
            .OrderBy(x => !x.Name!.StartsWith(search.Trim(), StringComparison.OrdinalIgnoreCase))
            .ThenBy(x => x.Item.Order)
            .ThenBy(x => x.Name!.Length)
            .Take(most)
            .ToList();
        var prices = new Dictionary<(string Type, string Id), MarketEntry>();
        foreach (var kind in found.Select(x => x.Item.Category).Distinct().Take(MostKinds))
        {
            foreach (var entry in await GetAsync(kind, cancellationToken)) prices.TryAdd((kind.Type, entry.Id), entry);
        }

        return found
            .Select(x => (prices.GetValueOrDefault((x.Item.Category.Type, x.Item.Id)) ?? new MarketEntry
            {
                Id = x.Item.Id,
                Name = x.Item.Name,
                BaseType = x.Item.BaseType,
                Variant = x.Item.Variant,
                Category = x.Item.Category,
                TradeId = x.Item.TradeId,
            }))
            .DistinctBy(x => (x.Category.Type, x.Id))
            .ToList();

        bool IsMatch(string name) => words.All(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Gets the picture of an item from the trade site, or null.
    /// </summary>
    /// <param name="name">The name in English.</param>
    public string? GetImage(string name)
    {
        var source = definitions.InvariantDefinitions;
        var current = images;
        if (current?.Source != source)
        {
            // Only the exchange has whole addresses. The other pictures are paths of the game, which the item tiles know.
            images = current = new Remembered<IReadOnlyDictionary<string, string>>(source, source.Where(x => x.Image?.StartsWith("https://", StringComparison.Ordinal) == true).GroupBy(x => x.Name).ToDictionary(x => x.Key, x => x.First().Image!, StringComparer.OrdinalIgnoreCase));
        }

        return current.Value.GetValueOrDefault(name);
    }

    private IReadOnlyList<MarketEntry> Read(MarketCategory category, object overview, DateTimeOffset time, Func<IReadOnlyList<MarketEntry>> entries)
    {
        // The overviews come from a file and are never the same object twice, so their time says whether they changed.
        var source = (time, overview.GetType());
        if (read.TryGetValue(category.Type, out var last) && last.Source.Equals(source) && last.Entries.Count > 0) return last.Entries;

        var result = entries();
        read[category.Type] = (source, result);
        return result;
    }

    private IReadOnlyDictionary<string, (string Id, string Name)> GetTradeNames(MarketCategory category) => ninja.ExchangeItems.Values.SelectMany(x => x)
        .Where(x => x.Type == category.Type && x is { TradeId: not null, Name: not null })
        .GroupBy(x => x.TradeId!)
        .ToDictionary(x => x.Key, x => (x.First().DetailsId, x.First().Name!));

    /// <summary>
    /// Everything poe.ninja has prices for. Read again when the game or its language changed.
    /// </summary>
    private IReadOnlyList<KnownItem> GetKnown()
    {
        var source = ninja.ExchangeItems;
        if (known is { } current && current.Source == source) return current.Value;

        var local = GetLocalNames();
        var order = MarketCategory.All.Select((x, i) => (x.Type, i)).ToDictionary(x => x.Type, x => x.i);
        var items = ninja.ExchangeItems.Values.SelectMany(x => x)
            .Where(x => x.Name != null)
            .Select(x => new KnownItem(MarketCategory.Get(x.Type, true), x.DetailsId, x.Name!, null, null, x.TradeId, local.GetValueOrDefault(x.DetailsId), order.GetValueOrDefault(x.Type, order.Count)))
            .Concat(ninja.StashItems.Values.SelectMany(x => x)
                .Where(x => x.Name != null)
                .Select(x => new KnownItem(MarketCategory.Get(x.Type, false), x.DetailsId, x.Name!, x.BaseType, x.Variant, null, local.GetValueOrDefault(x.DetailsId), order.GetValueOrDefault(x.Type, order.Count))))
            .ToList();
        known = new Remembered<IReadOnlyList<KnownItem>>(source, items);
        return items;
    }

    /// <summary>
    /// The names in the language of the game, by the id on poe.ninja. Empty for English.
    /// </summary>
    private Dictionary<string, string> GetLocalNames()
    {
        var result = new Dictionary<string, string>();
        if (ReferenceEquals(definitions.Definitions, definitions.InvariantDefinitions)) return result;

        foreach (var definition in definitions.Definitions)
        {
            foreach (var id in (definition.NinjaExchangeItemIds ?? []).Concat(definition.NinjaStashItemIds ?? [])) result.TryAdd(id, definition.Name);
        }

        return result;
    }

    /// <summary>
    /// Something that was worked out from the data of the game, and is only good for that.
    /// </summary>
    private sealed record Remembered<T>(object Source, T Value);

    private sealed record KnownItem(MarketCategory Category, string Id, string Name, string? BaseType, string? Variant, string? TradeId, string? LocalName, int Order);
}
