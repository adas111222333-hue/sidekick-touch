using System.Globalization;
using Sidekick.Apis.Poe.Trade.Models;
using Sidekick.Builds.Items;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// Says what an item on sale has more or less than the item of the player, so that the player can see how much its price means.
/// </summary>
/// <param name="items">Reads both items.</param>
public sealed class ItemComparer(IItemAdvisor items)
{
    /// <summary>
    /// Smaller differences than this share change no price.
    /// </summary>
    private const double SmallShare = 0.05;

    /// <summary>
    /// Compares two items.
    /// </summary>
    /// <param name="mineText">The item of the player as the game copies it.</param>
    /// <param name="other">The item on sale.</param>
    /// <param name="keys">The stats that make the price, in the words of the item. They come first.</param>
    /// <returns>The differences, or null when one of the items can't be read.</returns>
    public IReadOnlyList<ItemDifference>? Compare(string mineText, ApiItem other, IEnumerable<string> keys)
    {
        if (items.Parse(mineText) is not { } mine || items.Parse(TradeItemText.Create(other, mine.ItemClass)) is not { } theirs) return null;

        var important = keys.ToList();
        var result = new List<ItemDifference>();
        AddNumber(mine.Numbers.DamagePerSecond, theirs.Numbers.DamagePerSecond, "dps", true);
        AddNumber(mine.Numbers.Armour, theirs.Numbers.Armour, "armour", false);
        AddNumber(mine.Numbers.Evasion, theirs.Numbers.Evasion, "evasion", false);
        AddNumber(mine.Numbers.EnergyShield, theirs.Numbers.EnergyShield, "energy shield", false);

        var (left, right) = (Read(mine), Read(theirs));
        foreach (var plain in left.Keys.Concat(right.Keys).Distinct())
        {
            var name = StatName.Get(plain);
            var isKey = important.Any(x => x.StartsWith(name, StringComparison.OrdinalIgnoreCase));
            var (own, on) = (left.GetValueOrDefault(plain), right.GetValueOrDefault(plain));
            if (!right.ContainsKey(plain)) result.Add(new ItemDifference($"no {name}", false, isKey));
            else if (!left.ContainsKey(plain)) result.Add(new ItemDifference(on == null ? $"also {name}" : $"also {Format(on.Value)}{GetUnit(plain)} {name}", true, isKey));
            else if (own is { } before && on is { } after && Math.Abs(after - before) > SmallShare * Math.Abs(before)) result.Add(new ItemDifference($"{(after > before ? "+" : "-")}{Format(Math.Abs(after - before))}{GetUnit(plain)} {name}", after > before, isKey));
        }

        // Two stats can have the same name, like the flat and the increased armour. "No armour" once is enough.
        return result.OrderByDescending(x => x.IsKey).DistinctBy(x => x.Text).ToList();

        void AddNumber(double own, double on, string name, bool isKey)
        {
            if (Math.Abs(on - own) >= Math.Max(1, SmallShare * Math.Max(own, on))) result.Add(new ItemDifference($"{(on > own ? "+" : "-")}{Math.Abs(on - own).ToString("#,0", CultureInfo.InvariantCulture)} {name}", on > own, isKey));
        }
    }

    /// <summary>
    /// Adds up the lines about the same thing, like the resistance of a ring and of its base.
    /// </summary>
    private static Dictionary<string, double?> Read(CopiedItem item) => item.Stats
        .GroupBy(StatLine.GetPlain, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(x => x.Key, x => x.Any(y => StatLine.GetValue(y) != null) ? x.Sum(y => StatLine.GetValue(y) ?? 0) : (double?)null, StringComparer.OrdinalIgnoreCase);

    private static string GetUnit(string plain) => plain.Contains("#%", StringComparison.Ordinal) ? "%" : string.Empty;

    private static string Format(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
}
