namespace Sidekick.Builds.Data;

/// <summary>
/// A passive in the game's tree.
/// </summary>
public sealed record PassiveNode
{
    /// <summary>The number of the passive, as in tree links and Path of Building.</summary>
    public int Id { get; init; }

    /// <summary>The text id used in .build files and in the game's log, e.g. "strength89".</summary>
    public string StringId { get; init; } = "";

    /// <summary>The name in the game.</summary>
    public string Name { get; init; } = "";

    /// <summary>The kind.</summary>
    public PassiveKind Kind { get; init; }

    /// <summary>What it gives, a line per stat.</summary>
    public IReadOnlyList<string> Stats { get; init; } = [];

    /// <summary>The ascendancy it belongs to, or null for the main tree.</summary>
    public string? Ascendancy { get; init; }

    /// <summary>Horizontal position in the tree. The whole tree is about 40000 units wide, neighbours are about 200 to 700 apart.</summary>
    public float X { get; init; }

    /// <summary>Vertical position in the tree, down is positive.</summary>
    public float Y { get; init; }

    /// <summary>The passives it is connected to, in both directions.</summary>
    public IReadOnlyList<int> Connections { get; init; } = [];

    /// <summary>True when it costs nothing although it isn't a start, e.g. the choice after a passive with a choice.</summary>
    public bool IsFree { get; init; }

    /// <summary>Passives that have to be taken before this one can be, besides a connected one. Empty for nearly all.</summary>
    public IReadOnlyList<int> UnlockedBy { get; init; } = [];

    /// <summary>The ascendancy that is needed to take this passive of the main tree, or null (e.g. the hidden paths of the Oracle).</summary>
    public string? OnlyForAscendancy { get; init; }

    /// <summary>The same passive as other classes see it, by class name. Use <see cref="Data.IBuildGameData.GetPassiveFor"/> to read it.</summary>
    public IReadOnlyDictionary<string, PassiveVariant> Variants { get; init; } = new Dictionary<string, PassiveVariant>();

    /// <summary>True for passives that belong to an ascendancy.</summary>
    public bool IsAscendancy => Ascendancy != null;

    /// <summary>True when taking it costs a point. Starts are free.</summary>
    public bool CostsPoint => !IsFree && Kind is not (PassiveKind.ClassStart or PassiveKind.AscendancyStart);
}
