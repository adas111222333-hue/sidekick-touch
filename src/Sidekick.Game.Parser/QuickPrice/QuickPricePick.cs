using Sidekick.Game.Parser.Filters.Types;

namespace Sidekick.Game.Parser.QuickPrice;

/// <summary>
/// One thing a quick price check looks for.
/// </summary>
/// <param name="Filter">Its filter on the price page.</param>
/// <param name="Worth">How much buyers care about it, from 0 to 1.</param>
public sealed record QuickPricePick(TradeFilter Filter, double Worth);
