using Sidekick.Game;
using Sidekick.Game.Parser.Items;

namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// Knows what to do with an item nobody buys.
/// </summary>
public static class ScrapAdvice
{
    /// <summary>
    /// For items without any better idea.
    /// </summary>
    public const string Vendor = "Sell it to a vendor for gold";

    private const string Trade = "Use it, or trade it on the Currency Exchange";

    /// <summary>
    /// Gets what brings the most.
    /// </summary>
    /// <param name="item">The item.</param>
    public static string Get(Item item)
    {
        if (item.InvariantDefinition is { NinjaExchangeItems.Count: > 0 }) return Trade;
        if (item.Game != GameType.Poe2 || item.ItemClass?.IsArea() == true) return Vendor;

        // Shards of these are worth more than those for the rarity.
        if (item.Properties.Sockets is { Count: > 0 }) return "Salvage it for Artificer's Shards";
        if (item.Properties.Quality > 0 && item.ItemClass?.IsGem() != true) return "Salvage it, the quality gives you Scraps or Whetstones";

        return item.Properties.Rarity switch
        {
            Rarity.Rare => "Disenchant it for Regal Shards",
            Rarity.Unique => "Disenchant it for Chance Shards",
            Rarity.Magic => "Disenchant it for Transmutation Shards",
            _ => Vendor,
        };
    }
}
