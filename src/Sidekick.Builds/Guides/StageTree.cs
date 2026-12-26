namespace Sidekick.Builds.Guides;

/// <summary>
/// Another passive tree of a stage, when the author shows more than one, e.g. steps while leveling.
/// </summary>
public sealed record StageTree
{
    /// <summary>The author's name for it.</summary>
    public string Name { get; init; } = "";

    /// <summary>Character level from which it is used, when the name has one.</summary>
    public int? FromLevel { get; init; }

    /// <summary>Passives of the main tree and the weapon sets, in the order to take them.</summary>
    public IReadOnlyList<StagePassive> Passives { get; init; } = [];

    /// <summary>Ascendancy passives, in the order to take them.</summary>
    public IReadOnlyList<StagePassive> AscendancyPassives { get; init; } = [];

    /// <summary>The author's note.</summary>
    public string? Note { get; init; }
}
