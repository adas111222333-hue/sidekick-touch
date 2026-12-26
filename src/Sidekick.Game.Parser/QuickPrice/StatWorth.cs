using System.Text.RegularExpressions;

namespace Sidekick.Game.Parser.QuickPrice;

/// <summary>
/// How much buyers care about a stat, from 0 for nobody to 1 for everybody. This is a rough list on purpose: it only has to say which few
/// stats of an item make its price, so that a price check doesn't look for all of them.
/// </summary>
internal static partial class StatWorth
{
    /// <summary>
    /// For stats that aren't in the list. They can be picked, but only when there is nothing better on the item.
    /// </summary>
    public const double Unknown = 0.4;

    /// <summary>
    /// Below this a stat is never looked for, unless nothing else is left.
    /// </summary>
    public const double Lowest = 0.38;

    /// <summary>
    /// The first match counts, so the exceptions come before the rules.
    /// </summary>
    private static readonly (Regex Text, double Worth)[] Stats =
    [
        // Nice to have, but nobody pays for them.
        (Create(@"stun|thorns|light radius|attribute requirements|accuracy|ailment threshold|knockback|flask|charm charges|gained for each enemy|per enemy killed|daze|blind"), 0.1),
        (Create(@"regenerat|leech|recharge|recoup"), 0.25),
        (Create(@"attribute|to (strength|dexterity|intelligence)"), 0.35),

        // The best a slot can have.
        (Create(@"^#% increased movement speed$"), 1),
        (Create(@"to level of all"), 1),
        (Create(@"^# to spirit$|increased spirit$|charm slot"), 0.95),
        (Create(@"maximum .*resistances?$"), 0.9),
        (Create(@"as extra"), 0.9),
        (Create(@"increased maximum life$"), 0.9),
        (Create(@"rarity of items found$"), 0.85),

        // Damage.
        (Create(@"^minions|^allies"), 0.5),
        (Create(@"critical"), 0.75),
        (Create(@"(attack|cast|skill|attack and cast) speed"), 0.75),
        (Create(@"adds # to # .*to attacks"), 0.7),
        (Create(@"spell damage|damage with attacks|projectile"), 0.75),
        (Create(@"penetrates?"), 0.65),
        (Create(@"increased .*damage"), 0.6),
        (Create(@"magnitude|area of effect|cooldown recovery"), 0.5),

        // Defences on jewellery. On armour they are part of its own numbers.
        (Create(@"increased maximum energy shield$|increased global"), 0.75),
        (Create(@"to maximum energy shield$"), 0.6),
        (Create(@"increased maximum mana$"), 0.5),
        (Create(@"maximum mana"), 0.35),
        (Create(@"armour|evasion|deflection|block"), 0.4),
    ];

    /// <summary>
    /// Gets how much buyers care about a stat.
    /// </summary>
    /// <param name="text">The stat in English as the trade site writes it, with "#" for its numbers.</param>
    public static double Get(string text) => Stats.Where(x => x.Text.IsMatch(text)).Select(x => (double?)x.Worth).FirstOrDefault() ?? Unknown;

    /// <summary>
    /// Whether a stat only changes the damage of the weapon it is on. The weapon shows the result as its damage per second.
    /// </summary>
    /// <param name="text">The stat in English.</param>
    public static bool IsWeaponDamage(string text) => WeaponDamageExpression().IsMatch(text);

    /// <summary>
    /// Whether a stat only changes the defences of the armour it is on.
    /// </summary>
    /// <param name="text">The stat in English.</param>
    public static bool IsArmourDefence(string text) => ArmourDefenceExpression().IsMatch(text);

    /// <summary>
    /// Whether a stat is counted together with others of its kind: life, and fire, cold and lightning resistance.
    /// </summary>
    /// <param name="text">The stat in English.</param>
    public static bool IsInTotals(string text) => TotalExpression().IsMatch(text);

    private static Regex Create(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [GeneratedRegex(@"^(adds # to # \w+ damage|#% increased (physical damage|attack speed|elemental damage)|# to accuracy rating)( \(local\))?$", RegexOptions.IgnoreCase)]
    private static partial Regex WeaponDamageExpression();

    [GeneratedRegex(@"^(# to (armour|evasion rating|maximum energy shield)|#% increased (armour|evasion rating|energy shield|block chance)(,? (and )?(armour|evasion rating|evasion|energy shield))*)( \(local\))?$", RegexOptions.IgnoreCase)]
    private static partial Regex ArmourDefenceExpression();

    [GeneratedRegex(@"^(# to maximum life|#% to (fire|cold|lightning|all elemental) resistances?|#% to (fire|cold|lightning) and (fire|cold|lightning) resistances)$", RegexOptions.IgnoreCase)]
    private static partial Regex TotalExpression();
}
