namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// What the deal finder did since the player started it.
/// </summary>
/// <param name="StartedAt">When it started.</param>
/// <param name="Seen">How many offers it looked at.</param>
/// <param name="Searches">How many searches it took.</param>
/// <param name="Found">How many deals it found.</param>
/// <param name="Problem">What went wrong the last time, or null.</param>
/// <param name="StoppedBy">Why it stopped by itself, or null.</param>
public sealed record DealTally(DateTimeOffset StartedAt, int Seen, int Searches, int Found, string? Problem, string? StoppedBy);
