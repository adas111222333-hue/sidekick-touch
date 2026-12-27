using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// What a character needs for another stage than the one it is in, to see it before switching.
/// </summary>
public sealed record StageComparison
{
    /// <summary>What is different in the guide between the two stages.</summary>
    public required StageChange Change { get; init; }

    /// <summary>How far the character is with the other stage.</summary>
    public required StageOverview Overview { get; init; }

    /// <summary>The skills of the other stage of which the character lacks the gem or a support.</summary>
    public IReadOnlyList<SkillAdvice> OpenSkills { get; init; } = [];

    /// <summary>Items of the other stage that the character doesn't have, in the order to get them.</summary>
    public IReadOnlyList<WantedItem> OpenItems { get; init; } = [];

    /// <summary>The spirit the character has. An estimate when nobody typed it in.</summary>
    public int Spirit { get; init; }

    /// <summary>True when <see cref="Spirit"/> is added up from what the app knows.</summary>
    public bool IsSpiritEstimate { get; init; }

    /// <summary>The attributes the character has, or null when they aren't known.</summary>
    public AttributeValues? Attributes { get; init; }

    /// <summary>True when <see cref="Attributes"/> is added up from what the app knows, so gear it doesn't know is missing in it.</summary>
    public bool AreAttributesEstimated { get; init; }

    /// <summary>The attributes that are missing, all zero when there are enough or when they aren't known.</summary>
    public AttributeValues MissingAttributes { get; init; }

    /// <summary>The attributes the support gems of the other stage need together.</summary>
    public AttributeValues SupportAttributes { get; init; }
}
