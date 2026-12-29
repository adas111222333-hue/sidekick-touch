namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// How a round went.
/// </summary>
/// <param name="Kinds">How many kinds of items were looked at.</param>
/// <param name="Searches">How many searches it took.</param>
/// <param name="Found">How many new deals it found.</param>
/// <param name="Problem">What the trade site said when something went wrong, or null.</param>
public sealed record DealRound(int Kinds, int Searches, int Found, string? Problem);
