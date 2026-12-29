using Sidekick.Modules.Items.Worth;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// One thing to look for: items of a class that one kind of buyer wants.
/// </summary>
/// <param name="Id">The same for the same search.</param>
/// <param name="Kind">The kind of items.</param>
/// <param name="Title">What the player reads while it is looked for.</param>
/// <param name="ItemClass">The class.</param>
/// <param name="Use">The buyer, or null for a unique.</param>
/// <param name="Unique">The unique with its usual price, or null.</param>
internal sealed record DealHunt(string Id, DealKind Kind, string Title, string ItemClass, ItemUse? Use, Prices.MarketEntry? Unique = null);
