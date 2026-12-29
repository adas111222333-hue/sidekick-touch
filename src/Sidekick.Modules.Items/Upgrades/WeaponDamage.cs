using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Builds.Guides;
using Sidekick.Game.Parser.Trade.Requests.Filters;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// The kind of damage of a weapon that counts for a build. It says more than all stats of the weapon, since it has the base, the speed and the quality in it.
/// </summary>
/// <param name="Id">What the trade site calls it.</param>
internal sealed record WeaponDamage(string Id)
{
    private static readonly WeaponDamage All = new("dps");

    private static readonly WeaponDamage Physical = new("pdps");

    private static readonly WeaponDamage Elemental = new("edps");

    private static readonly string[] Elements = ["Fire", "Cold", "Lightning"];

    /// <summary>
    /// These are only held for their stats.
    /// </summary>
    private static readonly HashSet<string> CasterClasses = new(StringComparer.OrdinalIgnoreCase) { "Wands", "Staves", "Sceptres", "Foci", "Quivers", "Shields", "Tower Shields", "Crest Shields", "Targes", "Bucklers", "Traps" };

    /// <summary>
    /// Finds out what counts.
    /// </summary>
    /// <param name="itemClass">The class of the weapon.</param>
    /// <param name="wanted">What the guide wants on it.</param>
    /// <returns>The kind, or null when nobody attacks with it.</returns>
    public static WeaponDamage? Find(string itemClass, IReadOnlyList<WantedStat> wanted)
    {
        if (CasterClasses.Contains(itemClass)) return null;

        var isPhysical = wanted.Any(x => Has(x, "Physical Damage"));
        var isElemental = wanted.Any(x => Elements.Any(y => Has(x, y + " Damage")) || Has(x, "Elemental Damage"));

        // Spells don't use the damage of the weapon, and some of them are cast with a dagger.
        if (!isPhysical && !isElemental && wanted.Any(x => Has(x, "Spell") || Has(x, "Cast Speed"))) return null;

        return isPhysical == isElemental ? All : isPhysical ? Physical : Elemental;

        static bool Has(WantedStat stat, string words) => stat.Text.Contains(words, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether a stat is already in the damage of the weapon.
    /// </summary>
    /// <param name="text">The stat in English.</param>
    public static bool Includes(string text) =>
        text.EndsWith("increased Physical Damage", StringComparison.OrdinalIgnoreCase)
        || text.EndsWith("increased Attack Speed", StringComparison.OrdinalIgnoreCase)
        || (text.StartsWith("Adds ", StringComparison.OrdinalIgnoreCase) && text.EndsWith(" Damage", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Gets how much an item on sale has, or 0.
    /// </summary>
    /// <param name="result">The item.</param>
    public double Get(TradeResult result) => result.Item.Extended is not { } numbers ? 0 : (Id switch
    {
        "pdps" => numbers.PhysicalDpsAtMax,
        "edps" => numbers.ElementalDpsAtMax,
        _ => numbers.DamagePerSecondAtMax,
    }) ?? 0;

    /// <summary>
    /// Asks for at least this much.
    /// </summary>
    /// <param name="filters">The filters of a search.</param>
    /// <param name="minimum">The least damage per second.</param>
    public void Set(EquipmentFilters filters, double minimum)
    {
        var value = new StatFilterValue { Min = minimum };
        if (Id == "pdps") filters.PhysicalDps = value;
        else if (Id == "edps") filters.ElementalDps = value;
        else filters.DamagePerSecond = value;
    }
}
