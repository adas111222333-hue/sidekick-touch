using System.Globalization;

namespace Sidekick.Modules.Items.Shop.Prices;

/// <summary>
/// What the currencies are worth, all in Exalted Orbs, because every other currency can be compared with them.
/// </summary>
/// <param name="Values">The value of each currency, by its id on the trade site.</param>
/// <param name="UpdatedAt">When they were loaded.</param>
public sealed record ShopRates(IReadOnlyDictionary<string, decimal> Values, DateTimeOffset UpdatedAt)
{
    /// <summary>
    /// The id of the Exalted Orb.
    /// </summary>
    public const string Exalted = "exalted";

    /// <summary>
    /// The id of the Divine Orb.
    /// </summary>
    public const string Divine = "divine";

    /// <summary>
    /// The id of the Chaos Orb.
    /// </summary>
    public const string Chaos = "chaos";

    /// <summary>
    /// Nothing is known but that an Exalted Orb is worth one.
    /// </summary>
    public static ShopRates Unknown { get; } = new(new Dictionary<string, decimal> { [Exalted] = 1 }, DateTimeOffset.MinValue);

    /// <summary>
    /// Whether prices in Divine Orbs can be compared with those in Exalted Orbs.
    /// </summary>
    public bool IsKnown => Get(Divine) != null;

    /// <summary>
    /// Gets what a currency is worth in Exalted Orbs, or null when it isn't known.
    /// </summary>
    /// <param name="currency">Its id on the trade site.</param>
    public decimal? Get(string? currency) => currency != null && Values.TryGetValue(currency == "exalt" ? Exalted : currency, out var value) && value > 0 ? value : null;

    /// <summary>
    /// Converts an amount, or returns null when one of the currencies isn't known.
    /// </summary>
    /// <param name="amount">The amount.</param>
    /// <param name="from">Its currency.</param>
    /// <param name="to">The other currency.</param>
    public decimal? Convert(decimal amount, string? from, string? to) => Get(from) is { } start && Get(to) is { } end ? amount * start / end : null;

    /// <summary>
    /// Gets a price in the currency players use for it: Divine Orbs from one on, and Exalted Orbs below.
    /// </summary>
    /// <param name="exalted">The price in Exalted Orbs.</param>
    public (decimal Amount, string Currency) GetUsual(decimal exalted) => Get(Divine) is { } divine && exalted >= divine ? (exalted / divine, Divine) : (exalted, Exalted);

    /// <summary>
    /// Writes an amount with as many digits as anybody cares about: "0.04", "2.5", "340", "12,500".
    /// </summary>
    /// <param name="amount">The amount.</param>
    public static string Format(decimal amount) => Math.Abs(amount) switch
    {
        0 => "0",
        < 0.001m => "<0.001",
        < 0.1m => amount.ToString("0.###", CultureInfo.InvariantCulture),
        < 10 => amount.ToString("0.##", CultureInfo.InvariantCulture),
        < 100 => amount.ToString("0.#", CultureInfo.InvariantCulture),
        _ => amount.ToString("#,0", CultureInfo.InvariantCulture),
    };

    /// <summary>
    /// Gets a short word for a currency, to read instead of its picture.
    /// </summary>
    /// <param name="currency">Its id on the trade site.</param>
    public static string GetShortName(string? currency) => currency switch
    {
        Exalted or "exalt" => "ex",
        Divine => "div",
        null => "?",
        _ => currency,
    };

    /// <summary>
    /// Writes a price in Exalted Orbs as text, e.g. "2.5 div".
    /// </summary>
    /// <param name="exalted">The price in Exalted Orbs.</param>
    public string Describe(decimal exalted)
    {
        var (amount, currency) = GetUsual(exalted);
        return $"{Format(amount)} {GetShortName(currency)}";
    }
}
