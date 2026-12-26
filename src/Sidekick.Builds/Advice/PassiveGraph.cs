namespace Sidekick.Builds.Advice;

/// <summary>
/// A part of the passive tree to draw, e.g. as SVG. Positions are in tree units, down is positive.
/// </summary>
public sealed record PassiveGraph
{
    /// <summary>The passives.</summary>
    public IReadOnlyList<PassiveGraphNode> Nodes { get; init; } = [];

    /// <summary>The lines between them.</summary>
    public IReadOnlyList<PassiveGraphEdge> Edges { get; init; } = [];

    /// <summary>Where to center the view: the middle of the next passives.</summary>
    public float FocusX { get; init; }

    /// <summary>Where to center the view.</summary>
    public float FocusY { get; init; }

    /// <summary>Left border of all passives.</summary>
    public float MinX { get; init; }

    /// <summary>Upper border of all passives.</summary>
    public float MinY { get; init; }

    /// <summary>Right border of all passives.</summary>
    public float MaxX { get; init; }

    /// <summary>Lower border of all passives.</summary>
    public float MaxY { get; init; }
}
