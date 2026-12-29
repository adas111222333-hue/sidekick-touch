namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// What the player has, and wants to get out of it.
/// </summary>
/// <param name="Budget">The most an item may cost in Exalted Orbs.</param>
/// <param name="Least">The least a deal has to bring in Exalted Orbs.</param>
internal sealed record DealGoal(decimal Budget, decimal Least)
{
    /// <summary>
    /// The least a deal has to be worth compared to its price. No two rare items are the same, so there has to be room for being wrong.
    /// </summary>
    private const decimal LeastFactor = 2;

    /// <summary>
    /// The same for things that have a price of their own.
    /// </summary>
    private const decimal LeastSureFactor = 1.6m;

    /// <summary>
    /// The same against a guess. It only decides what gets compared for real, so it can be wrong.
    /// </summary>
    private const decimal LooseFactor = 1.4m;

    private const decimal LooseShare = 0.75m;

    /// <summary>
    /// The trade site gives out ten items at a time.
    /// </summary>
    public const int PageSize = 10;

    /// <summary>
    /// Whether an item is a deal.
    /// </summary>
    /// <param name="price">What it costs.</param>
    /// <param name="worth">What others like it cost.</param>
    /// <param name="isSure">Whether everybody knows what it is worth, like a unique.</param>
    public bool IsDeal(decimal price, decimal worth, bool isSure) => worth >= price * (isSure ? LeastSureFactor : LeastFactor) && (worth * Deal.Undercut) - price >= Least;

    /// <summary>
    /// Whether an item could be a deal, so that a search for others like it makes sense.
    /// </summary>
    /// <param name="price">What it costs.</param>
    /// <param name="guess">What it could be worth.</param>
    public bool MayBeDeal(decimal price, decimal guess) => price <= Budget && guess >= price * LooseFactor && (guess * Deal.Undercut) - price >= Least * LooseShare;
}
