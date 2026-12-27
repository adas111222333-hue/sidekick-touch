using Sidekick.Builds.Advice;
using Sidekick.Modules.Items.Shop.Prices;

namespace Sidekick.Modules.Items.Shop.List;

/// <summary>
/// Adds up what each stage of the guide still costs, with the prices that are known without a search.
/// </summary>
/// <param name="stages">The advice for the stages.</param>
/// <param name="builder">Writes the lists.</param>
/// <param name="market">The usual prices.</param>
/// <param name="found">The prices of earlier searches.</param>
/// <param name="book">Knows what the player has.</param>
public sealed class StageCosts(StageAdviser stages, ShoppingListBuilder builder, MarketPrices market, ShoppingPrices found, ShopBook book)
{
    /// <summary>
    /// Gets the costs by the id of the stage.
    /// </summary>
    /// <param name="advice">The character and its build.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public async Task<IReadOnlyDictionary<string, StageCost>> GetAsync(BuildAdvice advice, CancellationToken cancellationToken)
    {
        var lists = new List<(BuildAdvice Stage, List<ShoppingItem> Items)>();
        foreach (var stage in advice.Guide.Stages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await stages.GetAsync(stage.Id) is not { } current || current.Stage.Id != stage.Id) continue;

            lists.Add((current, builder.Create(current, advice.Character.Level).DistinctBy(x => x.Key).Where(x => !x.IsOwned && !book.IsOwned(advice.Guide.Id, x.Key)).ToList()));
        }

        var prices = await market.FindAsync(lists.SelectMany(x => x.Items).Where(x => x.HasMarketPrice).Select(x => x.Name), cancellationToken);
        return lists.ToDictionary(x => x.Stage.Stage.Id, x =>
        {
            var known = x.Items.Select(item => ((item.HasMarketPrice ? prices.GetValueOrDefault(item.Name)?.Price : null) ?? found.Get(x.Stage, item)?.Price) * item.Count).ToList();
            return new StageCost(known.Sum() ?? 0, known.All(price => price != null));
        });
    }
}
