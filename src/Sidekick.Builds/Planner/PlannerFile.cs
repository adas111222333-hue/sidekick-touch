using System.Text.Json.Serialization;

namespace Sidekick.Builds.Planner;

/// <summary>
/// The content of a .build file, see https://www.pathofexile.com/developer/docs/game#buildplanner.
/// </summary>
internal sealed record PlannerFile
{
    /// <summary>The name in the game's list.</summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>The author of the guide.</summary>
    [JsonPropertyName("author")]
    public string? Author { get; init; }

    /// <summary>The text under the name.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; init; }

    /// <summary>The id of the ascendancy, e.g. "Witch3".</summary>
    [JsonPropertyName("ascendancy")]
    public string? Ascendancy { get; init; }

    /// <summary>The passives.</summary>
    [JsonPropertyName("passives")]
    public IReadOnlyList<PlannerPassive> Passives { get; init; } = [];

    /// <summary>The skills with their supports.</summary>
    [JsonPropertyName("skills")]
    public IReadOnlyList<PlannerSkill> Skills { get; init; } = [];

    /// <summary>Hints on the gear slots.</summary>
    [JsonPropertyName("inventory_slots")]
    public IReadOnlyList<PlannerSlot> Slots { get; init; } = [];
}
