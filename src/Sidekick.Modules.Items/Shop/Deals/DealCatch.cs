namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// What one look brought.
/// </summary>
/// <param name="Deals">The deals.</param>
/// <param name="Mark">What was learned about the search.</param>
/// <param name="Seen">How many offers it looked at.</param>
/// <param name="Searches">How many searches it took.</param>
/// <param name="Problem">What the trade site said when something went wrong, or null.</param>
internal sealed record DealCatch(IReadOnlyList<Deal> Deals, DealMark Mark, int Seen, int Searches, string? Problem);
