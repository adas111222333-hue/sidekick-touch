namespace Sidekick.Builds.Advice;

/// <summary>
/// Runes or soul cores to put in the sockets of an item.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Count">How many of it.</param>
public sealed record WantedRune(string Name, int Count);
