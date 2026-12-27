namespace Sidekick.Modules.Items.AreaInformation;

/// <summary>
/// The mods of waystones that make a map harder, with the texts of the trade site.
/// </summary>
public static class WaystoneMods
{
    /// <summary>
    /// Gets all of them, those that hurt the most first.
    /// </summary>
    public static IReadOnlyList<WaystoneMod> All { get; } =
    [
        new("extra-elemental", "Extra elemental damage", "extra fire|extra cold|extra lightning",
            "Monsters deal #% of Damage as Extra Fire", "Monsters deal #% of Damage as Extra Cold", "Monsters deal #% of Damage as Extra Lightning") { IsDangerous = true },
        new("extra-chaos", "Extra chaos damage", "extra chaos", "Monsters deal #% of Damage as Extra Chaos") { IsDangerous = true },
        new("penetration", "Penetrates resistances", "penetrates", "Monster Damage Penetrates #% Elemental Resistances") { IsDangerous = true },
        new("maximum-resistances", "Lower maximum resistances", "maximum player", "#% maximum Player Resistances") { IsDangerous = true },
        new("critical-hits", "Critical hits", "critical hit c|critical damage b", "Monsters have #% increased Critical Hit Chance", "Monsters have #% Critical Damage Bonus") { IsDangerous = true },
        new("recovery", "Less recovery", "less recovery", "Players have #% less Recovery Rate of Life and Energy Shield") { IsDangerous = true },
        new("elemental-weakness", "Elemental weakness", "elemental weak", "Players are periodically Cursed with Elemental Weakness") { IsDangerous = true },
        new("speed", "Faster monsters", "monster attack s|monster cast s|monster movement s|cast and mov",
            "#% increased Monster Attack Speed", "#% increased Monster Cast Speed", "#% increased Monster Movement Speed", "Monsters have #% increased Attack, Cast and Movement Speed") { IsDangerous = true },
        new("damage", "More monster damage", "increased monster damage", "#% increased Monster Damage"),
        new("enfeeble", "Enfeeble", "enfeeble", "Players are periodically Cursed with Enfeeble"),
        new("temporal-chains", "Temporal chains", "temporal", "Players are periodically Cursed with Temporal Chains"),
        new("cooldown", "Slower cooldowns", "cooldown rec", "Players have #% less Cooldown Recovery Rate"),
        new("flasks", "Fewer flask charges", "flask charges", "Players gain #% reduced Flask Charges"),
        new("armour-break", "Break your armour", "break armour", "Monsters Break Armour equal to #% of Physical Damage dealt"),
        new("projectiles", "Extra projectiles", "additional proj", "Monsters fire # additional Projectiles"),
        new("area", "Bigger areas", "increased area of", "Monsters have #% increased Area of Effect"),
        new("shocked-ground", "Shocked ground", "shocked ground", "Area has patches of Shocked Ground"),
        new("ignited-ground", "Ignited ground", "ignited ground", "Area has patches of Ignited Ground"),
        new("chilled-ground", "Chilled ground", "chilled ground", "Area has patches of Chilled Ground"),
        new("mana-ground", "Mana siphoning ground", "siphoning", "Area has patches of Mana Siphoning Ground"),
        new("life", "More monster life", "monster life", "#% more Monster Life"),
        new("resistances", "Resist elements", "monster elemental res", "+#% Monster Elemental Resistances"),
        new("armoured", "Armoured monsters", "are armoured", "Monsters are Armoured"),
        new("evasive", "Evasive monsters", "are evasive", "Monsters are Evasive"),
        new("energy-shield", "Monsters get energy shield", "maximum life as extra", "Monsters gain #% of maximum Life as Extra maximum Energy Shield"),
        new("crit-reduction", "Take less from crits", "extra damage from crit", "Monsters take #% reduced Extra Damage from Critical Hits"),
        new("curse-effect", "Curses do less", "effect of curses", "#% less effect of Curses on Monsters"),
        new("ailment-threshold", "Harder to ailment or stun", "ailment threshold|stun threshold", "Monsters have #% increased Ailment Threshold", "Monsters have #% increased Stun Threshold"),
        new("ailments", "Ailments on you", "ailment app|freeze b|shock c|flammability", "Monster have #% increased Elemental Ailment Application",
            "Monsters have #% increased Freeze Buildup", "Monsters have #% increased Shock Chance", "Monsters inflict #% increased Flammability Magnitude"),
        new("stun", "Stun you more", "stun b", "Monsters have #% increased Stun Buildup"),
        new("bleeding", "Bleeding", "bleeding", "Monsters have #% chance to inflict Bleeding on Hit"),
        new("poison", "Poison", "to poison", "Monsters have #% chance to Poison on Hit"),
        new("accuracy", "Accurate monsters", "accuracy", "Monsters have #% increased Accuracy Rating"),
        new("charges", "Steal charges", "steal power", "Monsters have #% chance to steal Power, Frenzy and Endurance charges on Hit"),
    ];

    /// <summary>
    /// Finds the mod of a line, or null for other lines.
    /// </summary>
    /// <param name="line">The line of a waystone.</param>
    public static WaystoneMod? Find(string line) => All.FirstOrDefault(mod => mod.IsMatch(line));
}
