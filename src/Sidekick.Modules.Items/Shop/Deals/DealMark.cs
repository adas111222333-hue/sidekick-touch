namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// What the deal finder learned about one search.
/// </summary>
public sealed record DealMark
{
    /// <summary>
    /// When it was done the last time.
    /// </summary>
    public DateTimeOffset? LookedAt { get; init; }

    /// <summary>
    /// How much it asks for. It depends on how many items there are and what they cost, which changes during a league.
    /// </summary>
    public int Strictness { get; init; } = DealQuery.Usual;

    /// <summary>
    /// How many hours of new offers it went through, when it is about those.
    /// </summary>
    public double Hours { get; init; }

    /// <summary>
    /// What the deals among them could bring, in Exalted Orbs.
    /// </summary>
    public double Gain { get; init; }
}
