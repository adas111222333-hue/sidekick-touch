using System.Text.Json.Serialization;

namespace Sidekick.Builds.Planner;

/// <summary>
/// A skill or a support gem in a .build file.
/// </summary>
internal sealed record PlannerSkill
{
    /// <summary>The id of the gem.</summary>
    [JsonPropertyName("id")]
    public required string Id { get; init; }

    /// <summary>The character levels it is shown for.</summary>
    [JsonPropertyName("level_interval")]
    public IReadOnlyList<int>? Levels { get; init; }

    /// <summary>The hint.</summary>
    [JsonPropertyName("additional_text")]
    public string? Text { get; init; }

    /// <summary>The supports of a skill, null for a support.</summary>
    [JsonPropertyName("support_skills")]
    public IReadOnlyList<PlannerSkill>? Supports { get; init; }
}
