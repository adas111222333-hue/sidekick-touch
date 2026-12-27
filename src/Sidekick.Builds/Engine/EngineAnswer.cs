namespace Sidekick.Builds.Engine;

/// <summary>
/// What the engine answers to every question.
/// </summary>
internal record EngineAnswer
{
    /// <summary>The number of the question.</summary>
    public int Id { get; init; }

    /// <summary>What went wrong, or null.</summary>
    public string? Error { get; init; }
}
