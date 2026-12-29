namespace Sidekick.Modules.Items.Shop.Round;

/// <summary>
/// How much of the longest limits was used at a time.
/// </summary>
/// <param name="At">The time.</param>
/// <param name="Used">The requests that counted, by the limit.</param>
public sealed record PaceMark(DateTimeOffset At, IReadOnlyDictionary<string, int> Used);
