namespace Sidekick.Builds.Advice;

/// <summary>
/// A persistent skill in the spirit budget.
/// </summary>
/// <param name="GemId">The gem id, or null when it isn't a known gem.</param>
/// <param name="Name">The name.</param>
/// <param name="Spirit">Spirit it uses at the gem level the character can use.</param>
/// <param name="FromLevel">Character level from which it can be used.</param>
/// <param name="CanUse">True when the level is high enough.</param>
/// <param name="Fits">True when it fits in the budget, in the guide's order.</param>
/// <param name="IsPerMinion">True when <paramref name="Spirit"/> is for a single minion, and more of them need more.</param>
public sealed record SpiritUse(string? GemId, string Name, int Spirit, int FromLevel, bool CanUse, bool Fits, bool IsPerMinion = false);
