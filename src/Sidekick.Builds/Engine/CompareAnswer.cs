namespace Sidekick.Builds.Engine;

/// <summary>
/// The answer to what items would change.
/// </summary>
internal sealed record CompareAnswer : EngineAnswer
{
    /// <summary>The numbers with what is worn now.</summary>
    public CharacterNumbers Numbers { get; init; } = new();

    /// <summary>The items, in the order they were asked for.</summary>
    public IReadOnlyList<ItemResult> Results { get; init; } = [];

    /// <summary>
    /// The places an item fits in.
    /// </summary>
    internal sealed record ItemResult
    {
        /// <summary>The places.</summary>
        public IReadOnlyList<SlotResult> Slots { get; init; } = [];
    }

    /// <summary>
    /// The numbers with an item in one place.
    /// </summary>
    internal sealed record SlotResult
    {
        /// <summary>The place, like "Ring 1".</summary>
        public string Slot { get; init; } = "";

        /// <summary>The name of the item that is there now, or null.</summary>
        public string? Worn { get; init; }

        /// <summary>The numbers of the character.</summary>
        public CharacterNumbers Numbers { get; init; } = new();
    }
}
