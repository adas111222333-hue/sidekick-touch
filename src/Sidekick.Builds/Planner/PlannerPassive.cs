using System.Text.Json.Serialization;

namespace Sidekick.Builds.Planner;

/// <summary>
/// A passive in a .build file.
/// </summary>
internal sealed record PlannerPassive
{
    /// <summary>The text id of the passive.</summary>
    [JsonPropertyName("id")]
    public required string Id { get; init; }

    /// <summary>1 or 2 for a passive of one weapon set. The game has no value for a third set.</summary>
    [JsonPropertyName("weapon_set")]
    public int? WeaponSet { get; init; }

    /// <summary>The character levels it is shown for.</summary>
    [JsonPropertyName("level_interval")]
    public IReadOnlyList<int>? Levels { get; init; }

    /// <summary>The hint.</summary>
    [JsonPropertyName("additional_text")]
    public string? Text { get; init; }
}
