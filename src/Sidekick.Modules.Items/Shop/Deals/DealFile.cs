using Sidekick.Modules.Items.Shop.Prices;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// What the deal finder remembers after a restart.
/// </summary>
public sealed record DealFile
{
    /// <summary>
    /// The league. The items of other leagues can't be bought.
    /// </summary>
    public string? League { get; init; }

    /// <summary>
    /// The kinds the player left out.
    /// </summary>
    public IReadOnlyList<DealKind> Skipped { get; init; } = [];

    /// <summary>
    /// What was found, the last one first.
    /// </summary>
    public IReadOnlyList<Deal> Deals { get; init; } = [];

    /// <summary>
    /// The ids of the items the player doesn't want to see again.
    /// </summary>
    public IReadOnlyList<string> Hidden { get; init; } = [];

    /// <summary>
    /// What was learned about each search, so that it goes on where it stopped.
    /// </summary>
    public IReadOnlyDictionary<string, DealMark> Marks { get; init; } = new Dictionary<string, DealMark>();

    /// <summary>
    /// The prices that were seen, by what was looked for.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<DealPoint>> Points { get; init; } = new Dictionary<string, IReadOnlyList<DealPoint>>();

    /// <summary>
    /// The least a deal has to bring, in its currency, or null for the usual.
    /// </summary>
    public decimal? Least { get; init; }

    /// <summary>
    /// The currency of it.
    /// </summary>
    public string LeastCurrency { get; init; } = ShopRates.Exalted;
}
