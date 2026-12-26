using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Builds.Items;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// An item on sale that could replace a worn one.
/// </summary>
/// <param name="Result">The item and its price.</param>
/// <param name="Text">The item as the game copies it, to open it on the price page.</param>
/// <param name="Item">The item as the build helper reads it.</param>
/// <param name="Verdict">How it fits the slot, or null when the build says nothing about it.</param>
public sealed record UpgradeOffer(TradeResult Result, string Text, CopiedItem? Item, SlotVerdict? Verdict);
