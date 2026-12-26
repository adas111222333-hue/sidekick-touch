using System.Text.Json.Serialization;

namespace Sidekick.Builds.Planner;

/// <summary>
/// A gear slot in a .build file.
/// </summary>
internal sealed record PlannerSlot
{
    /// <summary>The inventory, e.g. "Helm1".</summary>
    [JsonPropertyName("inventory_id")]
    public required string Id { get; init; }

    /// <summary>The place in it. Flasks and charms share one inventory.</summary>
    [JsonPropertyName("slot_x")]
    public int X { get; init; }

    /// <summary>The unique item that belongs here.</summary>
    [JsonPropertyName("unique_name")]
    public string? UniqueName { get; init; }

    /// <summary>The hint.</summary>
    [JsonPropertyName("additional_text")]
    public string? Text { get; init; }
}
