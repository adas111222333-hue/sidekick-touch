using Sidekick.Modules.Items.Shop.Set;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// An item on sale for much less than others like it.
/// </summary>
/// <param name="Kind">What kind of item it is.</param>
/// <param name="Item">The item and its offer.</param>
/// <param name="Worth">What the next one like it costs in Exalted Orbs, without those that look like a mistake too.</param>
/// <param name="Others">How many others like it are on sale.</param>
/// <param name="Chance">How sure it is.</param>
/// <param name="Reason">Why people want it.</param>
/// <param name="ListedAt">Since when it is on sale.</param>
/// <param name="FoundAt">When it was found.</param>
public sealed record Deal(DealKind Kind, SetFileItem Item, double Worth, int Others, DealChance Chance, string Reason, DateTimeOffset ListedAt, DateTimeOffset FoundAt)
{
    /// <summary>
    /// What is left after making it a bit cheaper than the others, which is how things sell.
    /// </summary>
    internal const decimal Undercut = 0.95m;

    /// <summary>
    /// Gets how long the others like it are on sale usually, or null. When all of them are new, they don't stay for long.
    /// </summary>
    public TimeSpan? UsualAge { get; init; }

    /// <summary>
    /// Gets a value indicating whether somebody else bought it.
    /// </summary>
    public bool IsGone { get; init; }

    /// <summary>
    /// Gets when that was noticed.
    /// </summary>
    public DateTimeOffset? GoneAt { get; init; }

    /// <summary>
    /// Gets a value indicating whether the seller wants more than when it was found.
    /// </summary>
    public bool IsPriceUp { get; init; }

    /// <summary>
    /// Gets the id of the offer.
    /// </summary>
    public string Id => Item.Id;

    /// <summary>
    /// Gets what it costs in Exalted Orbs.
    /// </summary>
    public double Price => Item.Price;

    /// <summary>
    /// Gets what selling it could bring in Exalted Orbs.
    /// </summary>
    public double Profit => (Worth * (double)Undercut) - Price;
}
