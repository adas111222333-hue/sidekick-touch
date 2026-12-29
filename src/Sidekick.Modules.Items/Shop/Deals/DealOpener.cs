using System.Globalization;
using Sidekick.Common.Exceptions;
using Sidekick.Common.Initialization;
using Sidekick.Common.Notices;
using Sidekick.Modules.Builds.Characters;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// Leads to a deal on the trade site. The click on "Travel to Hideout" there is always the player's own: that is the rule of the trade site.
/// </summary>
/// <param name="finder">Knows whether it is still there.</param>
/// <param name="upgrades">Knows the link to it.</param>
/// <param name="browser">Opens it.</param>
/// <param name="notices">Tells the player who is in the game.</param>
public sealed class DealOpener(DealFinder finder, UpgradeFinder upgrades, OutsideBrowser browser, NoticeBoard notices) : IInitializableService
{
    /// <inheritdoc/>
    public int Priority => 0;

    /// <inheritdoc/>
    public Task Initialize()
    {
        // The settings can start everything a second time.
        finder.Found -= Tell;
        finder.Found += Tell;
        return Task.CompletedTask;
    }

    /// <summary>
    /// Below this many times the price, it isn't worth the work any more.
    /// </summary>
    public const double StillDeal = 1.3;

    /// <summary>
    /// Opens the page of the deal, if somebody else wasn't faster.
    /// </summary>
    /// <param name="deal">The deal.</param>
    /// <returns>The link, or what is wrong.</returns>
    public async Task<(Uri? Link, string? Problem)> GoAsync(Deal deal)
    {
        try
        {
            if (await finder.LookAgainAsync(deal) is not { } now) return (null, "Somebody else was faster, it's sold.");
            if (now.Worth < now.Price * StillDeal) return (null, "The price went up since I found it. Look at it again before you buy.");
            if (now.Item.ToItem().Offer is not { } offer || upgrades.GetBuyUri(offer, new UpgradeOptions().Status) is not { } uri) return (null, "This one has no page of its own.");

            await browser.OpenAsync(uri);
            return (uri, null);
        }
        catch (SidekickException e)
        {
            return (null, e.Message);
        }
    }

    /// <summary>
    /// The same from the middle of the game. What happens is said above it.
    /// </summary>
    /// <param name="deal">The deal.</param>
    public async Task GoFromGameAsync(Deal deal)
    {
        notices.Add(new Notice(NoticeKind.Money, "On my way", "I check if it's still there, then your browser opens. Press Travel to Hideout on the page.") { IsAnswer = true });
        if (await GoAsync(deal) is { Problem: { } problem }) notices.Add(new Notice(NoticeKind.Money, deal.Item.Item.Name, problem, GetPage(deal)) { IsAnswer = true });
    }

    /// <summary>
    /// Gets the page with everything about the deal.
    /// </summary>
    /// <param name="deal">The deal.</param>
    public static string GetPage(Deal deal) => $"/money/deals/{Uri.EscapeDataString(deal.Id)}";

    private void Tell(IReadOnlyList<Deal> deals)
    {
        // The risky ones are on the page, but nobody should leave a fight for them.
        var good = deals.Where(x => x.Chance != DealChance.Risky).ToList();
        if (good.MaxBy(x => x.Profit) is not { } best) return;

        var title = good.Count == 1 ? $"Deal: {best.Item.Item.Name}" : $"{good.Count} deals, the best: {best.Item.Item.Name}";
        var text = string.Create(CultureInfo.InvariantCulture, $"Costs {ShopRates.Format((decimal)best.Price)} ex, could bring {ShopRates.Format((decimal)Math.Round(best.Profit))} ex more. {best.Reason}");
        notices.Add(new Notice(NoticeKind.Money, title, text, GetPage(best)) { Go = () => GoFromGameAsync(best) });
    }
}
