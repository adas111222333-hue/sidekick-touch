namespace Sidekick.Builds;

/// <summary>
/// Something the player ticked by hand that can still be taken back. A finger easily hits the wrong line.
/// </summary>
/// <param name="Title">What was ticked, e.g. "Cut Lightning Arrow".</param>
/// <param name="At">When it was ticked.</param>
public sealed record UndoableTick(string Title, DateTimeOffset At);
