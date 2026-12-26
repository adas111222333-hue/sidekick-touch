using Sidekick.Builds.Models;

namespace Sidekick.Builds.Data;

/// <summary>
/// A character class.
/// </summary>
public sealed record ClassInfo
{
    /// <summary>The name, e.g. "Duelist".</summary>
    public string Name { get; init; } = "";

    /// <summary>The passive where the class starts in the tree.</summary>
    public int StartNodeId { get; init; }

    /// <summary>The attributes a new character has.</summary>
    public AttributeValues BaseAttributes { get; init; }

    /// <summary>The ascendancies.</summary>
    public IReadOnlyList<AscendancyInfo> Ascendancies { get; init; } = [];
}
