namespace Sidekick.Builds.Guides;

/// <summary>
/// A stat the guide wants on an item.
/// </summary>
public sealed record WantedStat
{
    /// <summary>The text of the guide, e.g. "+# to maximum Life" or "50% increased Spell Damage".</summary>
    public string Text { get; init; } = "";

    /// <summary>The number the guide shows, when it is a single one. A hint, not a hard minimum.</summary>
    public double? Value { get; init; }

    /// <summary>True when the author marks it as a must have.</summary>
    public bool IsRequired { get; init; }
}
