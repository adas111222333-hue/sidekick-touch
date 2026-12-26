namespace Sidekick.Builds.Data;

/// <summary>
/// The name and stats of a passive for one class.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Stats">What it gives, a line per stat.</param>
public sealed record PassiveVariant(string Name, IReadOnlyList<string> Stats);
