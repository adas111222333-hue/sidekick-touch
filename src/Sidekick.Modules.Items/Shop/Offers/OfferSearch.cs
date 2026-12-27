using System.Text.Json;
using Sidekick.Common.Extensions;
using Sidekick.Game.Parser.Filters.Definitions;

namespace Sidekick.Modules.Items.Shop.Offers;

/// <summary>
/// A search on the trade site for something that isn't a gear slot: a unique, a jewel, a charm or a gem. It is the address of its page and can be saved.
/// </summary>
public sealed record OfferSearch
{
    /// <summary>
    /// The class of everything that is traded at the Currency Exchange of the game: runes, uncut gems, essences and so on.
    /// </summary>
    public const string ExchangeClass = "Stackable Currency";

    /// <summary>
    /// What it is about, for the player.
    /// </summary>
    public string Title { get; init; } = "";

    /// <summary>
    /// The name of a unique, or null.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// The base type or the name of a gem, or null for any.
    /// </summary>
    public string? Type { get; init; }

    /// <summary>
    /// The class of the item as in the game, e.g. "Jewels".
    /// </summary>
    public string? ItemClass { get; init; }

    /// <summary>
    /// The wanted stats, as the guide writes them.
    /// </summary>
    public IReadOnlyList<string> Stats { get; init; } = [];

    /// <summary>
    /// The highest price in Exalted Orbs, or null for any.
    /// </summary>
    public int? MaxPrice { get; init; }

    /// <summary>
    /// Whether corrupted items count: null for both, or only with or without.
    /// </summary>
    public bool? IsCorrupted { get; init; }

    /// <summary>
    /// Which sellers count, in the words of the trade site.
    /// </summary>
    public string Status { get; init; } = PlayerStatusFilterFactory.Securable;

    /// <summary>
    /// Whether it is a unique.
    /// </summary>
    public bool IsUnique() => Name != null;

    /// <summary>
    /// Whether the Currency Exchange of the game sells it, where it is cheaper and faster than from a single seller.
    /// </summary>
    public bool IsExchange() => ItemClass == ExchangeClass;

    /// <summary>
    /// Gets the address of the page that shows the offers.
    /// </summary>
    public string GetPage() => $"/shop/offers/{JsonSerializer.Serialize(this).EncodeBase64Url()}";

    /// <summary>
    /// Reads the search from the address of its page, or returns null when it isn't one.
    /// </summary>
    /// <param name="text">The last part of the address.</param>
    public static OfferSearch? Read(string? text)
    {
        try
        {
            return text.DecodeBase64Url() is { Length: > 0 } json ? JsonSerializer.Deserialize<OfferSearch>(json) : null;
        }
        catch (Exception e) when (e is JsonException or FormatException)
        {
            return null;
        }
    }
}
