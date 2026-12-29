using System.Collections.Concurrent;
using Sidekick.Modules.Items.Worth;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// All rare items that were loaded since the app was started. Most of what a search for others like an item would tell is among them already, and it costs
/// nothing to look here first.
/// </summary>
/// <param name="worth">Knows what buyers want.</param>
internal sealed class DealPool(ItemWorth worth)
{
    /// <summary>
    /// How many items of a class are kept. The market moves, so the oldest ones go first.
    /// </summary>
    private const int MostItems = 1500;

    /// <summary>
    /// How much of the numbers of an item others need, the same as in a search for them.
    /// </summary>
    private const double SameShare = 0.7;

    private readonly Dictionary<string, List<Entry>> entries = [];

    /// <summary>
    /// Adds items.
    /// </summary>
    /// <param name="itemClass">Their class.</param>
    /// <param name="found">The items with their prices.</param>
    public void Add(string itemClass, IEnumerable<(string Id, WorthItem Item, decimal Price)> found)
    {
        var all = entries.GetValueOrDefault(itemClass) ?? [];
        var ids = all.Select(x => x.Id).ToHashSet();
        all.AddRange(found.Where(x => ids.Add(x.Id)).Select(x => new Entry(x.Id, x.Item, (double)x.Price)));
        if (all.Count > MostItems) all.RemoveRange(0, all.Count - MostItems);
        entries[itemClass] = all;
    }

    /// <summary>
    /// Gets what others like an item cost, so far as they were seen.
    /// </summary>
    /// <param name="id">The id of the item.</param>
    /// <param name="reading">The item.</param>
    /// <returns>The price in Exalted Orbs, or null when there were too few.</returns>
    public double? GetPrice(string id, WorthReading reading)
    {
        if (entries.GetValueOrDefault(reading.Item.ItemClass) is not { } all || reading.Keys.Count == 0) return null;

        var others = all
            .Where(x => x.Id != id)
            .Select(x => (x.Price, Reading: x.Readings.GetOrAdd(reading.Use, use => worth.Read(x.Item, use))))
            .Where(x => IsLike(reading, x.Reading))
            .Select(x => (x.Price, Ahead: reading.Score - x.Reading.Score))
            .ToList();
        return DealEstimate.Get(others);
    }

    /// <summary>
    /// Whether a buyer could take another item instead: about as much of what matters the most, and of nearly all of the rest.
    /// </summary>
    private static bool IsLike(WorthReading wanted, WorthReading other)
    {
        var missing = wanted.Keys.Skip(1).Count(x => !Has(x));
        return Has(wanted.Keys[0]) && missing <= (wanted.Keys.Count >= 6 ? 2 : wanted.Keys.Count >= 4 ? 1 : 0);

        bool Has(WorthPart part) => other.Parts.Any(x => x.Wish == part.Wish && x.Value >= part.Value * SameShare);
    }

    private sealed record Entry(string Id, WorthItem Item, double Price)
    {
        public ConcurrentDictionary<ItemUse, WorthReading> Readings { get; } = new();
    }
}
