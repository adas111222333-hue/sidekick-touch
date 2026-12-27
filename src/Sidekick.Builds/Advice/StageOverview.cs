using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// How far a character is with a stage of its guide.
/// </summary>
public sealed record StageOverview
{
    /// <summary>The stage.</summary>
    public required BuildStage Stage { get; init; }

    /// <summary>True for the stage that is followed now.</summary>
    public bool IsCurrent { get; init; }

    /// <summary>True for the stage that fits the character's level. It is the current one unless the player pinned another.</summary>
    public bool FitsLevel { get; init; }

    /// <summary>Skills and supports. Those that come with an item aren't counted.</summary>
    public Progress Gems { get; init; }

    /// <summary>Gear without flasks and charms.</summary>
    public Progress Gear { get; init; }

    /// <summary>Passives, those of the ascendancy included.</summary>
    public Progress Passives { get; init; }

    /// <summary>False when the app doesn't know the character's gear yet, then <see cref="Gear"/> says nothing.</summary>
    public bool IsGearKnown { get; init; }

    /// <summary>False when the app doesn't know the character's passives yet, then <see cref="Passives"/> says nothing.</summary>
    public bool ArePassivesKnown { get; init; }

    /// <summary>The spirit all persistent skills of the stage need together.</summary>
    public int Spirit { get; init; }

    /// <summary>The attributes everything in the stage needs, with gems at the level the guide shows.</summary>
    public AttributeValues Attributes { get; init; }
}
