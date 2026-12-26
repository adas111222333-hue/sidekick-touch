using Sidekick.Builds.Models;

namespace Sidekick.Builds.Guides;

/// <summary>
/// A passive the stage takes.
/// </summary>
public sealed record StagePassive
{
    /// <summary>The number of the passive in the tree, see <see cref="Data.IBuildGameData.FindPassive(int)"/>.</summary>
    public int NodeId { get; init; }

    /// <summary>0 for both weapon sets, or 1, 2 or 3 when it is taken with weapon set points.</summary>
    public int WeaponSet { get; init; }

    /// <summary>The attribute to pick on a travel node, when the guide says so.</summary>
    public GameAttribute? Attribute { get; init; }

    /// <summary>Character level from which it is taken, when the guide says so.</summary>
    public int? FromLevel { get; init; }

    /// <summary>True when the author lists this passive as one of the goals.</summary>
    public bool IsPriority { get; init; }

    /// <summary>The author's note.</summary>
    public string? Note { get; init; }
}
