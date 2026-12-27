using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Engine;
using Sidekick.Builds.Items;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// An item on sale that could replace a worn one.
/// </summary>
/// <param name="Result">The item and its price.</param>
/// <param name="Text">The item as the game copies it, to open it on the price page.</param>
/// <param name="Item">The item as the build helper reads it.</param>
/// <param name="Verdict">How it fits the slot, or null when the build says nothing about it.</param>
/// <param name="Price">The price in Exalted Orbs, or null when its currency has no known rate.</param>
/// <param name="Score">How much it has of what is wanted. 100 is a good item with everything, great ones can have more.</param>
public sealed record UpgradeOffer(TradeResult Result, string Text, CopiedItem? Item, SlotVerdict? Verdict, double? Price, double Score)
{
    /// <summary>
    /// Whether it is better than the worn item, or null when nothing is worn or known.
    /// </summary>
    public bool? IsBetter { get; init; }

    /// <summary>
    /// The resistances of the character without the worn item, or null when they aren't known.
    /// </summary>
    public ResistanceSwap? Resistances { get; init; }

    /// <summary>
    /// What it does for the character in this slot, or null when that isn't worked out.
    /// </summary>
    public NumbersChange? Effect { get; init; }

    /// <summary>
    /// Whether it is worth wearing, or null when nothing is known. The worked out numbers count more than the stats, but they know nothing about things
    /// like movement speed or rarity. So when they are about the same, good stats are enough.
    /// </summary>
    public bool? IsWorthIt => Effect == null ? IsBetter : Effect.Worth > 1 || (IsBetter == true && Effect.Worth > -AboutTheSame);

    /// <summary>
    /// A difference in percent that good stats can make up for.
    /// </summary>
    private const double AboutTheSame = 3;
}
