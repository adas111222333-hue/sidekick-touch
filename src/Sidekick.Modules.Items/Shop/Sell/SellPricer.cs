using Microsoft.Extensions.Logging;
using Sidekick.Common.Exceptions;
using Sidekick.Modules.Items.Exchange;
using Sidekick.Modules.Items.QuickPrice;

namespace Sidekick.Modules.Items.Shop.Sell;

/// <summary>
/// Puts prices on the items of the sell pile. They are the same as in the price check. What poe.ninja knows needs no search. For everything else it says
/// first whether a search makes sense, because the trade site only allows a few.
/// </summary>
/// <param name="estimator">Finds out what items are worth.</param>
/// <param name="logger">The logger.</param>
public sealed class SellPricer(PriceEstimator estimator, ILogger<SellPricer> logger)
{
    /// <summary>
    /// Reads an item and says what is known about its price without a search.
    /// </summary>
    /// <param name="text">The text the game copied.</param>
    /// <returns>The item, or null when it can't be read.</returns>
    public async Task<SellItem?> ReadAsync(string text)
    {
        if (estimator.Read(text) is not { } item) return null;

        var type = item.Type ?? item.Definition.Name;
        var result = new SellItem
        {
            Text = text,
            Name = string.IsNullOrEmpty(item.Name) ? type : item.Name,
            BaseType = item.InvariantTradeItem?.Type ?? item.InvariantDefinition?.Name,
            Rarity = item.Properties.Rarity.ToString(),
            Count = StackSize.Read(text),
            Scrap = ScrapAdvice.Get(item),
        };
        var outlook = await estimator.LookAsync(item);
        if (outlook.Usual is { } usual)
        {
            return result with
            {
                State = SellState.Usual,
                Price = usual.Low,
                Note = usual.Confidence == PriceConfidence.Guess ? "Few are traded, so take it as a guess" : null,
            };
        }

        return result with
        {
            State = outlook.IsWorthSearch ? SellState.Open : outlook is { CanSearch: true, Reason: not null } ? SellState.Junk : SellState.Unknown,
            Note = outlook.Reason,
        };
    }

    /// <summary>
    /// Looks on the trade site for what items like it cost.
    /// </summary>
    /// <param name="sold">The item.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    public async Task<SellItem> SearchAsync(SellItem sold, CancellationToken cancellationToken = default)
    {
        try
        {
            var estimate = await estimator.EstimateAsync(sold.Text, cancellationToken: cancellationToken);
            return sold with
            {
                State = estimate?.Low == null ? SellState.Unknown : SellState.Found,
                Price = estimate?.Low,
                UpTo = estimate?.High > estimate?.Low ? estimate?.High : null,
                Note = estimate?.Note ?? "This has no price of its own",
            };
        }
        catch (SidekickException e)
        {
            return sold with { State = SellState.Open, Note = e.Message };
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(e, "[Sell] The search for {Name} failed.", sold.Name);
            return sold with { State = SellState.Open, Note = "The trade site didn't answer" };
        }
    }
}
