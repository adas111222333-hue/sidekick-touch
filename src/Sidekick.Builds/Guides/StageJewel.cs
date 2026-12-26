namespace Sidekick.Builds.Guides;

/// <summary>
/// A jewel in the passive tree.
/// </summary>
public sealed record StageJewel
{
    /// <summary>The jewel socket in the tree, or null when the guide doesn't say where.</summary>
    public int? NodeId { get; init; }

    /// <summary>Name of the unique jewel, or null.</summary>
    public string? UniqueName { get; init; }

    /// <summary>The base, e.g. "Sapphire".</summary>
    public string? BaseType { get; init; }

    /// <summary>Wanted stats, the most important first.</summary>
    public IReadOnlyList<WantedStat> Stats { get; init; } = [];

    /// <summary>The author's note.</summary>
    public string? Note { get; init; }
}
