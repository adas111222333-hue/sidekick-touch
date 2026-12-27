using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// The attributes the build needs.
/// </summary>
public sealed record AttributesAdvice
{
    /// <summary>What the character has, or null when it isn't known and can't be estimated.</summary>
    public AttributeValues? Current { get; init; }

    /// <summary>True when <see cref="Current"/> is added up from what the app knows (class, passives, rewards, gear).</summary>
    public bool IsEstimate { get; init; }

    /// <summary>Attributes from passives with a free choice, when the app doesn't know what was picked. They are not in <see cref="Current"/>.</summary>
    public int Unassigned { get; init; }

    /// <summary>What to pick on the next passive with a free choice when the guide doesn't say: the attribute that is missing most. Null when none is.</summary>
    public GameAttribute? BestPick { get; init; }

    /// <summary>Needed for the gems and gear in use now.</summary>
    public AttributeValues NeededNow { get; init; }

    /// <summary>Needed within the next levels.</summary>
    public AttributeValues NeededSoon { get; init; }

    /// <summary>Needed for all support gems of the stage together, also those that come later. The guide calls it the support gem capacity.</summary>
    public AttributeValues Supports { get; init; }

    /// <summary>Needed for everything in the stage, with the gems at the level the guide shows.</summary>
    public AttributeValues NeededForStage { get; init; }

    /// <summary>What asks for the most, the highest first.</summary>
    public IReadOnlyList<AttributeNeed> Needs { get; init; } = [];
}
