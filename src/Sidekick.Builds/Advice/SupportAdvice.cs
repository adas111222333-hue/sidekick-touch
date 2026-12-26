using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Advice;

/// <summary>
/// A support gem of a skill with where it stands.
/// </summary>
/// <param name="Support">The support in the guide.</param>
/// <param name="Gem">The gem in the game data, or null when it isn't known.</param>
/// <param name="State">Where it stands.</param>
/// <param name="FromLevel">Character level from which it can be used.</param>
public sealed record SupportAdvice(StageSupport Support, GemInfo? Gem, AdviceState State, int FromLevel);
