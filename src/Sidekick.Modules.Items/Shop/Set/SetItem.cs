using System.Globalization;
using System.Text.RegularExpressions;
using Sidekick.Builds.Items;
using Sidekick.Modules.Items.Extras;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// Something that can go into a slot of a full set.
/// </summary>
/// <param name="Id">Says which one it is. Each item is on sale only once.</param>
/// <param name="Text">The item as the game copies it.</param>
/// <param name="Item">The item.</param>
/// <param name="Price">What it costs in Exalted Orbs. Nothing for what the player has already.</param>
/// <param name="Score">How much of what the guide wants it has, 100 is a good item with everything.</param>
/// <param name="Offer">The offer, or null for an item of the player.</param>
public sealed partial record SetItem(string Id, string Text, CopiedItem Item, double Price, double Score, UpgradeOffer? Offer)
{
    /// <summary>
    /// Gets when it was on sale for sure.
    /// </summary>
    public DateTimeOffset SeenAt { get; init; } = DateTimeOffset.Now;

    /// <summary>
    /// Gets a value indicating whether it is a unique that the guide doesn't name.
    /// </summary>
    public bool IsExtra { get; init; }

    /// <summary>
    /// Gets a value indicating whether the player bought it for the set.
    /// </summary>
    public bool IsBought { get; init; }

    /// <summary>
    /// Gets a value indicating whether the player has it already.
    /// </summary>
    public bool IsMine => Offer == null || IsBought;

    /// <summary>
    /// Gets how many empty sockets it has for runes with resistances. Runes in weapons are about damage, and jewellery has none.
    /// </summary>
    public int RuneSockets { get; } = Item.Numbers.DamagePerSecond > 0 || Text.Contains("(rune)", StringComparison.Ordinal) || Text.Contains("\nCorrupted", StringComparison.Ordinal) ? 0 : Item.Sockets + SocketRoom.Get(Item.ItemClass, Item.Sockets, Text);

    /// <summary>
    /// Gets how much more often it lets rare items drop, in percent.
    /// </summary>
    public double Rarity { get; } = Item.Stats.Select(x => FindRarity.Match(x)).Where(x => x.Success).Sum(x => double.Parse(x.Groups[1].Value, CultureInfo.InvariantCulture));

    [GeneratedRegex(@"^(\d+)% increased Rarity of Items found", RegexOptions.IgnoreCase)]
    private static partial Regex FindRarity { get; }
}
