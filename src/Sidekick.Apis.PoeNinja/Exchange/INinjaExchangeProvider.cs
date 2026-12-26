using Sidekick.Game.ItemDefinitions;
using Sidekick.Game.Parser.Items;
namespace Sidekick.Apis.PoeNinja.Exchange;

public interface INinjaExchangeProvider
{
    Task<List<NinjaCurrency>> GetInfo(Item item);
    Task<List<NinjaCurrency>> GetInfo(ItemDefinition? itemDefinition);

    /// <summary>
    /// Gets what the currencies are worth in another one, by their ids on the trade site.
    /// </summary>
    /// <param name="currency">The currency to express them in, e.g. "exalted".</param>
    Task<IReadOnlyDictionary<string, decimal>> GetRates(string currency);
}
