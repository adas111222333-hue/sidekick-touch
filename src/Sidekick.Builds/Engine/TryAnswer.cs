namespace Sidekick.Builds.Engine;

/// <summary>
/// The answer to what items would do in one slot of a planned character.
/// </summary>
internal sealed record TryAnswer : EngineAnswer
{
    /// <summary>The items, in the order they were asked for.</summary>
    public IReadOnlyList<ItemResult> Results { get; init; } = [];

    /// <summary>
    /// What one item does.
    /// </summary>
    internal sealed record ItemResult
    {
        /// <summary>The numbers of the character, or null when the item doesn't fit.</summary>
        public CharacterNumbers? Numbers { get; init; }
    }
}
