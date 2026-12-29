namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// What the deal finder does next.
/// </summary>
/// <param name="Title">What the player reads meanwhile.</param>
/// <param name="Hunt">What to look for, or null.</param>
/// <param name="Deal">A deal that may be sold by now, or null.</param>
internal sealed record DealStep(string Title, DealHunt? Hunt, Deal? Deal);
