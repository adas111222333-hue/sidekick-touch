using Sidekick.Builds.Engine;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;
using Sidekick.Modules.Items.Shop.Prices;

namespace Sidekick.Modules.Items.Craft;

/// <summary>
/// Finds out whether an item of a planned character has room for one more modifier, and which orb adds the best one.
/// </summary>
/// <param name="engine">Knows what every modifier does for the character.</param>
/// <param name="items">Reads the items.</param>
/// <param name="market">Knows what the orbs cost.</param>
public sealed class RoomAdviser(IDamageEngine engine, IItemAdvisor items, MarketPrices market)
{
    /// <summary>
    /// Less than this in percent is not worth an orb.
    /// </summary>
    private const double GoodWorth = 2;

    private const int MostHopes = 3;

    /// <summary>
    /// Tries everything that can still be on an item.
    /// </summary>
    /// <param name="outfit">The character with everything it wears.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="cancellationToken">Stops it.</param>
    /// <returns>The hint, or null when nothing can be added.</returns>
    public async Task<RoomHint?> GetAsync(Outfit outfit, GearSlot slot, CancellationToken cancellationToken = default)
    {
        if (outfit.Gear.GetValueOrDefault(slot) is not { } text || items.Parse(text) is not { IsUnique: false, Rarity: "Rare" } item || CraftableItem.GetObstacle(item) != null) return null;
        if (await engine.GetCraftAsync(outfit, slot, cancellationToken) is not { } options || options.OpenPrefixes + options.OpenSuffixes is not (> 0 and var room)) return null;

        var entries = await market.FindAsync(CraftOdds.Currencies, cancellationToken);
        var prices = entries.Where(x => x.Value.Price != null).ToDictionary(x => x.Key, x => x.Value.Price!.Value, StringComparer.OrdinalIgnoreCase);
        var ways = CraftOdds.GetWays(options, x => x.Change is { Worth: >= GoodWorth });

        // Without prices, the best odds are the best way.
        var best = CraftOdds.GetCheapest(ways, prices);
        var hopes = options.Modifiers
            .Where(x => (x.IsPrefix ? options.OpenPrefixes : options.OpenSuffixes) > 0 && x.Change is { Worth: >= GoodWorth })
            .GroupBy(x => (x.IsPrefix, x.Group))
            .Select(x => x.MinBy(y => y.Tier)!)
            .OrderByDescending(x => x.Change!.Worth)
            .Take(MostHopes)
            .Select(x => (x.Text, x.Change!))
            .ToList();
        return new RoomHint(slot, room, best?.Way ?? ways.MaxBy(x => x.Chance), best?.Try, hopes);
    }
}
