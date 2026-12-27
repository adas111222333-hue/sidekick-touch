using Sidekick.Builds.Models;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Round;

/// <summary>
/// What to buy together for an amount of money.
/// </summary>
/// <param name="Offers">One offer for some of the slots, with how many points better it is than what is worn. The most important first.</param>
/// <param name="Price">What they cost together, in Exalted Orbs.</param>
public sealed record UpgradePlan(IReadOnlyList<(GearSlot Slot, UpgradeOffer Offer, double Gain)> Offers, double Price);
