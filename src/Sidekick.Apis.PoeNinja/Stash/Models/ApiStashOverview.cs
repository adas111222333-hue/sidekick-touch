using System.Text.Json.Serialization;
using Sidekick.Apis.PoeNinja.Exchange.Models;

namespace Sidekick.Apis.PoeNinja.Stash.Models;

public class ApiStashOverview : IJsonOnDeserialized
{
    public DateTimeOffset LastUpdated { get; set; } = DateTimeOffset.Now;

    /// <summary>
    /// What the main currencies are worth, for the overviews that have every price only in one of them.
    /// </summary>
    public ApiExchangeCore? Core { get; set; }

    public List<ApiStashLine> Lines { get; set; } = [];

    /// <summary>
    /// poe.ninja has a price in each currency for Path of Exile 1, but for Path of Exile 2 only one price and the exchange rates. Everything that shows
    /// prices wants them in each currency.
    /// </summary>
    public void OnDeserialized()
    {
        if (Core?.Primary == null)
        {
            return;
        }

        var (chaos, divine, exalted) = (GetRate("chaos"), GetRate("divine"), GetRate("exalted"));
        foreach (var line in Lines.Where(x => x.PrimaryValue > 0))
        {
            if (line.ChaosValue == 0) line.ChaosValue = line.PrimaryValue * chaos;
            if (line.DivineValue == 0) line.DivineValue = line.PrimaryValue * divine;
            if (line.ExaltedValue == 0) line.ExaltedValue = line.PrimaryValue * exalted;
        }
    }

    /// <summary>
    /// How many of a currency the main one is worth, or 0 when that isn't known.
    /// </summary>
    private decimal GetRate(string currency) => Core!.Primary == currency ? 1 : Core.Rates.GetValueOrDefault(currency);
}
