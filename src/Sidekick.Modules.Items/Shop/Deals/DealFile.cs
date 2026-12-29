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
    /// When each search was done the last time, so that the next round looks at something else.
    /// </summary>
    public IReadOnlyDictionary<string, DateTimeOffset> LookedAt { get; init; } = new Dictionary<string, DateTimeOffset>();

    /// <summary>
    /// How much each search asks for. It depends on how many items there are, which changes during a league.
    /// </summary>
    public IReadOnlyDictionary<string, int> Strictness { get; init; } = new Dictionary<string, int>();
}
