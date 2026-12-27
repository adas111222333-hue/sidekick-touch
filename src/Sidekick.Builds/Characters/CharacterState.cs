using System.Text.Json.Serialization;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Characters;

/// <summary>
/// Everything known about a character, from the game's log, from an import and from what the player ticks. It is saved per character.
/// Never changed in place, use <see cref="ICharacterTracker.UpdateAsync"/>.
/// </summary>
public sealed record CharacterState
{
    /// <summary>Id of the character, its name in lower case.</summary>
    public string Id { get; init; } = "";

    /// <summary>The name.</summary>
    public string Name { get; init; } = "";

    /// <summary>The class, e.g. "Duelist". Null until it is known.</summary>
    public string? ClassName { get; init; }

    /// <summary>The ascendancy, or null before the first trial.</summary>
    public string? Ascendancy { get; init; }

    /// <summary>The level.</summary>
    public int Level { get; init; } = 1;

    /// <summary>Id of the area the character is in, e.g. "G1_4".</summary>
    public string? AreaId { get; init; }

    /// <summary>Name of the area.</summary>
    public string? AreaName { get; init; }

    /// <summary>Level of the area.</summary>
    public int AreaLevel { get; init; }

    /// <summary>The highest act seen in the log, 0 when unknown.</summary>
    public int HighestAct { get; init; }

    /// <summary>True once an endgame area was entered.</summary>
    public bool ReachedEndgame { get; init; }

    /// <summary>When it was last seen in the log or changed.</summary>
    public DateTimeOffset LastSeen { get; init; }

    /// <summary>How often it died since the app follows it.</summary>
    public int Deaths { get; init; }

    /// <summary>The guide it follows.</summary>
    public string? GuideId { get; init; }

    /// <summary>The stage the player picked by hand, or null to choose it by level.</summary>
    public string? PinnedStageId { get; init; }

    /// <summary>Ids of the steps the player ticked, see <see cref="Advice.NextStep.Id"/>.</summary>
    public IReadOnlySet<string> DoneSteps { get; init; } = new HashSet<string>();

    /// <summary>Campaign rewards that are done, by reward id.</summary>
    public IReadOnlyDictionary<string, RewardProgress> Rewards { get; init; } = new Dictionary<string, RewardProgress>();

    /// <summary>Item text (as copied in the game) per slot, both weapon sets included.</summary>
    public IReadOnlyDictionary<GearSlot, string> Equipment { get; init; } = new Dictionary<GearSlot, string>();

    /// <summary>Passives the character is known to have: node number to weapon set (0 for both sets).</summary>
    public IReadOnlyDictionary<int, int> Passives { get; init; } = new Dictionary<int, int>();

    /// <summary>
    /// True when <see cref="Passives"/> holds the whole tree (from an import of the character), false when it is only what was ticked or seen in the log.
    /// </summary>
    public bool PassivesAreComplete { get; init; }

    /// <summary>Gems the character has: gem id to gem level (0 when only ticked).</summary>
    public IReadOnlyDictionary<string, int> Gems { get; init; } = new Dictionary<string, int>();

    /// <summary>Attributes typed in by the player or imported, or null to estimate them.</summary>
    public AttributeValues? Attributes { get; init; }

    /// <summary>Total spirit typed in by the player or imported, or null to add it up from rewards and gear.</summary>
    public int? Spirit { get; init; }

    /// <summary>Finished ascendancy trials (steps 1 to 4). Null to derive it from the points or the ticks.</summary>
    public int? TrialsDone { get; init; }

    /// <summary>When the last import of the character was, or null.</summary>
    public DateTimeOffset? ImportedAt { get; init; }

    /// <summary>The page the character can be read from again, or null.</summary>
    public string? ProfileUrl { get; init; }

    /// <summary>
    /// The Path of Building code of the last import, or null when there was none. What changed since then is in the other properties.
    /// </summary>
    public string? Code { get; init; }

    /// <summary>The skill whose damage counts, or null for the strongest one.</summary>
    public string? MainSkill { get; init; }

    /// <summary>"Level 12 Duelist", for a label.</summary>
    [JsonIgnore]
    public string Summary => $"Level {Level} {Ascendancy ?? ClassName ?? "character"}";
}
