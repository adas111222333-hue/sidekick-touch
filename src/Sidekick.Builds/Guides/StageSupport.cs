using Sidekick.Builds.Models;

namespace Sidekick.Builds.Guides;

/// <summary>
/// A support gem in a skill of a stage.
/// </summary>
public sealed record StageSupport
{
    /// <summary>The gem id as used in .build files, or null when it isn't a known gem.</summary>
    public string? GemId { get; init; }

    /// <summary>The support's name.</summary>
    public string Name { get; init; } = "";

    /// <summary>What kind of gem it is. Usually a support, but meta gems hold skill gems.</summary>
    public GemKind Kind { get; init; } = GemKind.Support;

    /// <summary>Character level from which it is used.</summary>
    public int? FromLevel { get; init; }

    /// <summary>The author's note.</summary>
    public string? Note { get; init; }
}
