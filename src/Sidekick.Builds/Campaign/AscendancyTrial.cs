namespace Sidekick.Builds.Campaign;

/// <summary>
/// A way to get ascendancy points.
/// </summary>
public sealed record AscendancyTrial
{
    /// <summary>Stable id.</summary>
    public string Id { get; init; } = "";

    /// <summary>1 for the first two points, up to 4 for the last two.</summary>
    public int Step { get; init; }

    /// <summary>The name of the trial.</summary>
    public string Name { get; init; } = "";

    /// <summary>The act, or 0 for the endgame.</summary>
    public int Act { get; init; }

    /// <summary>The area.</summary>
    public string AreaName { get; init; } = "";

    /// <summary>Ids of the areas in the game's log.</summary>
    public IReadOnlyList<string> AreaIds { get; init; } = [];

    /// <summary>The level of the trial, which is about the level a character should have.</summary>
    public int Level { get; init; }

    /// <summary>Ascendancy points it gives.</summary>
    public int Points { get; init; }

    /// <summary>What to do, in one or two short sentences.</summary>
    public string Task { get; init; } = "";
}
