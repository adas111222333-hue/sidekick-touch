using Sidekick.Builds.Campaign;

namespace Sidekick.Builds.Advice;

/// <summary>
/// An ascendancy trial with where it stands.
/// </summary>
/// <param name="Trial">The trial.</param>
/// <param name="IsDone">True when the character finished it.</param>
/// <param name="CanDoNow">True when it is the next one and the character's level is about right.</param>
public sealed record TrialAdvice(AscendancyTrial Trial, bool IsDone, bool CanDoNow);
