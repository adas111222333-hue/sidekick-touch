using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Engine;

/// <summary>
/// A character that only exists as a plan: a stage of a guide at a level.
/// </summary>
public sealed record PlannedCharacter
{
    /// <summary>The same key means the same character, so it isn't loaded again. Only <see cref="MainSkill"/> and <see cref="OtherSkill"/> may differ.</summary>
    public required string Key { get; init; }

    /// <summary>The class. Null when only the ascendancy is known.</summary>
    public string? ClassName { get; init; }

    /// <summary>The ascendancy, or null.</summary>
    public string? Ascendancy { get; init; }

    /// <summary>The level.</summary>
    public int Level { get; init; }

    /// <summary>The passives, the ascendancy passives, the skills and the jewels. Its gear isn't used, only what it needs of attributes.</summary>
    public required BuildStage Stage { get; init; }

    /// <summary>
    /// The skill whose damage counts and whose weapon set is used, or null for the strongest one of the stage. That can only be told with a weapon in the gear.
    /// </summary>
    public string? MainSkill { get; init; }

    /// <summary>
    /// The skill of the other weapon set that counts as well. Empty for none, null for the strongest one, which has to be found out for every new gear.
    /// </summary>
    public string? OtherSkill { get; init; }
}
