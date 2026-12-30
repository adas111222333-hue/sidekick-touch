using Sidekick.Builds.Items;

namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// What sells in Path of Exile 2. Everything the app believes about the market of rare items is in this file, so this is the place to correct it.
/// The numbers of the stats come from the game data, here is only what people want and how much. Checked for version 1.0, December 2026.
/// </summary>
internal static class WantedItems
{
    private static readonly string[] AttackWeapons =
    [
        "Bows", "Crossbows", "Spears", "Quarterstaves", "Talismans", "Daggers", "Claws", "Flails", "One Hand Axes", "One Hand Maces", "One Hand Swords", "Two Hand Axes", "Two Hand Maces", "Two Hand Swords",
    ];

    /// <summary>
    /// Gets everybody who buys rare items.
    /// </summary>
    public static IReadOnlyList<ItemUse> Uses { get; } =
    [
        // Weapons people hit with are bought for their damage per second, everything else on them is a bonus.
        new("attackers", AttackWeapons, [Damage(WishSum.AllDamage), .. Attacks()]) { Must = "damage", WithoutMust = 0.2, Dream = 3 },
        new("physical attackers", AttackWeapons, [Damage(WishSum.PhysicalDamage), .. Attacks()]) { Must = "damage", WithoutMust = 0.2, Dream = 3 },
        new("elemental attackers", AttackWeapons, [Damage(WishSum.ElementalDamage), Wish("elemental damage", 0.6, "#% increased Elemental Damage with Attacks"), .. Attacks()]) { Must = "damage", WithoutMust = 0.2, Dream = 3 },
        new("trappers", ["Traps"], [Damage(WishSum.AllDamage), Wish("trap levels", 1.5, "# to Level of all Trap Skills"), Wish("trap limit", 0.6, "# to Trap Limit"), Wish("cooldown", 0.5, "#% increased Cooldown Recovery Rate for throwing Traps"), Wish("critical chance", 0.4, "#% increased Critical Hit Chance")]) { Dream = 3 },

        // Levels are what makes a caster weapon. Without them, it is for leveling.
        new("casters", ["Wands", "Staves"],
        [
            SpellLevels(1.6),
            Wish("spell damage", 0.9, "#% increased Spell Damage"),
            Wish("cast speed", 0.8, "#% increased Cast Speed"),
            Wish("extra damage", 0.75, "Gain #% of Damage as Extra Cold Damage", "Gain #% of Damage as Extra Fire Damage", "Gain #% of Damage as Extra Lightning Damage"),
            Wish("critical chance", 0.6, "#% increased Critical Hit Chance for Spells"),
            Wish("critical damage", 0.6, "#% increased Critical Spell Damage Bonus"),
            Wish("extra projectiles", 0.5, "#% chance for Spell Skills to fire # additional Projectiles"),
            Wish("mana", 0.2, "# to maximum Mana"),
        ]) { Must = "levels" },
        new("minion builds", ["Sceptres"],
        [
            Wish("minion levels", 1.4, "# to Level of all Minion Skills"),
            Wish("spirit", 1, "#% increased Spirit"),
            Wish("damage of allies", 0.8, "Allies in your Presence deal #% increased Damage"),
            Wish("speed of allies", 0.8, "Allies in your Presence have #% increased Attack Speed", "Allies in your Presence have #% increased Cast Speed"),
            Wish("critical hits of allies", 0.6, "Allies in your Presence have #% increased Critical Hit Chance", "Allies in your Presence have #% increased Critical Damage Bonus"),
            Wish("minion life", 0.6, "Minions have #% increased maximum Life"),
            Wish("resistances of allies", 0.3, "Allies in your Presence have #% to all Elemental Resistances"),
        ]) { Must = "minion levels" },
        new("casters", ["Foci"],
        [
            Defences(1),
            Wish("spell damage", 0.9, "#% increased Spell Damage"),
            Wish("cast speed", 0.85, "#% increased Cast Speed"),
            Wish("critical chance", 0.65, "#% increased Critical Hit Chance for Spells"),
            Wish("critical damage", 0.65, "#% increased Critical Spell Damage Bonus"),
            Wish("levels", 0.7, "# to Level of all Spell Skills"),
            Wish("mana", 0.3, "# to maximum Mana"),
            .. Resistances(0.4),
        ]),
        new("bow builds", ["Quivers"],
        [
            Wish("extra arrows", 1, "Bow Attacks have #% Surpassing chance to fire an additional Projectile"),
            Wish("projectile levels", 0.9, "# to Level of all Projectile Skills"),
            Wish("attack speed", 0.9, "#% increased Attack Speed"),
            Wish("critical damage", 0.75, "#% increased Critical Damage Bonus for Attack Damage"),
            Wish("critical chance", 0.65, "#% increased Critical Hit Chance for Attacks"),
            Wish("bow damage", 0.7, "#% increased Damage with Bow Skills"),
            Wish("added damage", 0.6, "Adds # to # Physical Damage to Attacks", "Adds # to # Lightning damage to Attacks", "Adds # to # Fire damage to Attacks", "Adds # to # Cold damage to Attacks"),
        ]),

        // Rings: one job each, with life and resistances next to it.
        new("attackers", ["Rings"],
        [
            Wish("added physical damage", 1, "Adds # to # Physical Damage to Attacks"),
            Wish("added elemental damage", 0.8, "Adds # to # Lightning damage to Attacks", "Adds # to # Fire damage to Attacks", "Adds # to # Cold damage to Attacks"),
            .. Protection(0.7, 0.55),
            Wish("attributes", 0.25, "# to Dexterity", "# to Strength", "# to all Attributes"),
        ]),
        new("casters", ["Rings"],
        [
            Wish("cast speed", 0.9, "#% increased Cast Speed"),
            Wish("levels", 0.9, "# to Level of all Spell Skills"),
            Wish("spell damage", 0.7, "#% increased Spell Damage", "#% increased Fire Damage", "#% increased Cold Damage", "#% increased Lightning Damage", "#% increased Chaos Damage"),
            Wish("critical chance", 0.55, "#% increased Critical Hit Chance for Spells"),
            Wish("critical damage", 0.55, "#% increased Critical Spell Damage Bonus"),
            .. Protection(0.6, 0.5),
            Wish("mana", 0.3, "# to maximum Mana"),
        ]),
        new("everybody who hunts for loot", ["Rings", "Amulets", "Helmets", "Gloves", "Boots"], [Wish("rarity", 1.3, "#% increased Rarity of Items found"), .. Protection(0.7, 0.55), Wish("movement speed", 1, "#% increased Movement Speed"), Wish("mana", 0.25, "# to maximum Mana")]) { Must = "rarity", WithoutMust = 0.35 },
        new("minion builds", ["Rings"],
        [
            Wish("minion speed", 0.8, "Minions have #% increased Attack and Cast Speed"),
            Wish("minion damage", 0.8, "Minions deal #% increased Damage"),
            Wish("minion critical hits", 0.5, "Minions have #% increased Critical Hit Chance", "Minions have #% increased Critical Damage Bonus"),
            Wish("minion life", 0.4, "Minions have #% increased maximum Life"),
            .. Protection(0.6, 0.5),
        ]) { Must = "minion damage", WithoutMust = 0.7 },

        // Amulets: later in a league, one without good levels has to be special in another way.
        AmuletFor("melee builds", "# to Level of all Melee Skills", Wish("critical damage", 0.8, "#% increased Critical Damage Bonus"), Wish("critical chance", 0.6, "#% increased Critical Hit Chance")),
        AmuletFor("projectile builds", "# to Level of all Projectile Skills", Wish("critical damage", 0.8, "#% increased Critical Damage Bonus"), Wish("critical chance", 0.6, "#% increased Critical Hit Chance")),
        AmuletFor("trappers", "# to Level of all Trap Skills", Wish("critical damage", 0.7, "#% increased Critical Damage Bonus")),
        AmuletFor("casters", "# to Level of all Spell Skills", Wish("cast speed", 0.75, "#% increased Cast Speed"), Wish("spell damage", 0.7, "#% increased Spell Damage"), Wish("critical damage", 0.7, "#% increased Critical Damage Bonus"), Wish("critical chance", 0.5, "#% increased Critical Hit Chance")),
        AmuletFor("minion builds", "# to Level of all Minion Skills"),
        new("players who want more spirit", ["Amulets"], [Wish("spirit", 1.4, "# to Spirit"), .. Protection(0.6, 0.45), Wish("energy shield", 0.8, "#% increased maximum Energy Shield")]) { Must = "spirit", WithoutMust = 0.5 },

        new("everybody", ["Belts"], [.. Protection(1, 0.65), Wish("energy shield", 0.45, "# to maximum Energy Shield"), Wish("minion levels", 0.7, "# to Level of all Minion Skills"), Wish("charms", 0.25, "#% increased Charm Charges gained", "#% reduced Charm Charges used"), Wish("flasks", 0.25, "#% increased Flask Charges gained", "Flasks gain # charges per Second"), Wish("strength", 0.2, "# to Strength")]),

        // Armour.
        new("everybody", ["Body Armours"],
        [
            Defences(1.5), .. Protection(0.8, 0.5),
            Wish("spirit", 1, "# to Spirit"),
            Wish("levels", 0.9, "# to Level of all Spell Skills"),
            Wish("deflection", 0.4, "Gain Deflection Rating equal to #% of Evasion Rating"),
            Wish("armour against elements", 0.4, "#% of Armour also applies to Elemental Damage"),
        ]) { Must = "defences", WithoutMust = 0.6 },
        new("everybody", ["Boots"],
        [
            Wish("movement speed", 1.4, "#% increased Movement Speed"), Defences(0.8), .. Protection(0.7, 0.55),
        ]) { Must = "movement speed", WithoutMust = 0.35 },
        new("attackers", ["Gloves"],
        [
            Wish("attack speed", 0.9, "#% increased Attack Speed"),
            Wish("melee levels", 1.1, "# to Level of all Melee Skills") with { SellsAlone = true },
            Wish("added damage", 0.55, "Adds # to # Physical Damage to Attacks", "Adds # to # Lightning damage to Attacks", "Adds # to # Fire damage to Attacks", "Adds # to # Cold damage to Attacks"),
            Wish("critical hits", 0.55, "#% increased Critical Hit Chance", "#% increased Critical Damage Bonus"),
            Defences(0.8), .. Protection(0.65, 0.5),
        ]),
        new("everybody", ["Gloves"], [Defences(1.2), .. Protection(0.8, 0.6)]) { Must = "defences", WithoutMust = 0.6 },
        new("everybody", ["Helmets"], [Defences(1.4), .. Protection(0.75, 0.55), Wish("critical chance", 0.35, "#% increased Critical Hit Chance")]) { Must = "defences", WithoutMust = 0.6 },
        new("minion builds", ["Helmets"], [Wish("minion levels", 1.3, "# to Level of all Minion Skills") with { SellsAlone = true }, Defences(1), .. Protection(0.6, 0.5)]) { Must = "minion levels", WithoutMust = 0.5 },
        new("everybody", ["Bucklers", "Targes", "Tower Shields", "Crest Shields"],
        [
            Defences(1), Wish("block", 0.6, "#% increased Block chance"),
            Wish("maximum resistances", 0.9, "#% to all Maximum Elemental Resistances", "#% to Maximum Fire Resistance", "#% to Maximum Cold Resistance", "#% to Maximum Lightning Resistance", "#% to Maximum Chaos Resistance"),
            .. Protection(0.7, 0.45),
        ]),

        // Jewels have four stats at most and all of them roll in a small range, so only the combination counts.
        Jewel("casters", "#% increased Cast Speed", "#% increased Critical Damage Bonus", "#% increased Critical Hit Chance for Spells", "#% increased Critical Spell Damage Bonus", "#% increased Spell Damage", "#% increased Critical Hit Chance"),
        Jewel("attackers", "#% increased Attack Speed", "#% increased Critical Damage Bonus", "#% increased Critical Damage Bonus for Attack Damage", "#% increased Critical Hit Chance for Attacks", "#% increased Attack Damage", "#% increased Critical Hit Chance"),
        Jewel("projectile builds", "#% increased Attack Speed", "#% increased Attack Speed with Bows", "#% increased Projectile Damage", "Projectiles have #% chance to Chain an additional time from terrain", "#% increased Critical Damage Bonus", "#% increased Damage with Bows", "#% increased bonuses gained from Equipped Quiver"),
        Jewel("minion builds", "Minions have #% increased Attack and Cast Speed", "Minions deal #% increased Damage", "Minions have #% increased Critical Damage Bonus", "Minions have #% increased Critical Hit Chance", "Minions have #% increased Area of Effect", "Minions have #% to all Elemental Resistances"),
        Jewel("energy shield builds", "#% increased maximum Energy Shield", "#% faster start of Energy Shield Recharge", "#% increased Energy Shield Recharge Rate", "#% increased Energy Shield from Equipped Focus", "#% increased Cast Speed", "#% increased Critical Damage Bonus", "#% increased Spell Damage"),
        Jewel("builds that fill big circles of passives", KnownStats.Radius + "#% increased Critical Damage Bonus", KnownStats.Radius + "#% increased Critical Spell Damage Bonus", KnownStats.Radius + "#% increased Critical Damage Bonus for Attack Damage", KnownStats.Radius + "#% increased Critical Hit Chance", KnownStats.Radius + "#% increased Critical Hit Chance for Attacks", KnownStats.Radius + "#% increased Critical Hit Chance for Spells", KnownStats.Radius + "#% increased Attack Speed", KnownStats.Radius + "#% increased Cast Speed", KnownStats.Radius + "Minions have #% increased Critical Damage Bonus", KnownStats.Radius + "Minions have #% increased Attack and Cast Speed", KnownStats.Radius + "#% faster start of Energy Shield Recharge") with { Dream = 3 },
        Jewel("elemental builds", "#% increased Elemental Damage", "Damage Penetrates #% Fire Resistance", "Damage Penetrates #% Cold Resistance", "Damage Penetrates #% Lightning Resistance", "#% increased Critical Damage Bonus", "#% increased Magnitude of Shock you inflict", "#% increased Critical Hit Chance"),

        // Tablets: one payoff for what the player farms, and the general ones multiply it. Without a payoff, most of them are thrown away.
        Tablet("everybody who runs maps", "extra modifiers"),
        Tablet("ritual farmers", "extra rerolls", Wish("extra rerolls", 1.5, "Ritual Altars in Map allow rerolling Favours # additional times", "Ritual Altars in Map allow rerolling Favours an additional time"), Wish("omens", 1.2, "Ritual Favours in Map have #% increased chance to be Omens"), Wish("tribute", 0.6, "Monsters Sacrificed at Ritual Altars in Map grant #% increased Tribute"), Wish("free rerolls", 0.5, "Favours Rerolled at Ritual Altars in Map have #% chance to cost no Tribute")),
        Tablet("expedition farmers", "extra remnants", Wish("extra remnants", 1.6, "Expeditions have #% Surpassing chance to contain an additional Verisium Remnant"), Wish("runic modifiers", 0.9, "Verisium Remnants have #% chance to add an additional Runic Modifier in Map"), Wish("logbooks", 0.7, "#% increased Quantity of Expedition Logbooks dropped by Runic Monsters in Map"), Wish("runic monsters", 0.6, "Map contains #% increased number of Runic Monster Markers")),
        Tablet("abyss farmers", "four extra abysses", Wish("four extra abysses", 1.6, "Map has #% chance to contain four additional Abysses"), Wish("abyssal depths", 0.9, "Abysses in Map have #% increased chance to lead to an Abyssal Depths"), Wish("extra rare abyss monsters", 0.9, "# additional Rare Monsters are spawned from Abysses in Map"), Wish("desecrated currency", 0.7, "#% increased chance for Desecrated Currency from Abysses in Map")),
        Tablet("breach farmers", "extra rare breach monsters", Wish("extra rare breach monsters", 1.6, "Unstable Breaches in Map spawn # additional Rare Monsters when Stabilised", "Unstable Breaches in Map spawn an additional Rare Monster when Stabilised"), Wish("hiveblood", 0.6, "#% increased Quantity of Hiveblood found in Map"), Wish("wombgifts", 0.6, "#% increased Quantity of Wombgifts found in Map"), Wish("strong breach monsters", 0.6, "#% increased Effectiveness of Rare Breach Monsters in Map")),
        Tablet("delirium farmers", "splinters", Wish("splinters", 1.1, "#% increased Stack size of Simulacrum Splinters found in Map"), Wish("fracturing mirrors", 0.8, "Delirium Fog in Map spawns #% increased Fracturing Mirrors"), Wish("delirium bosses", 0.7, "Delirium Encounters in Map are #% more likely to spawn Unique Bosses"), Wish("delirium packs", 0.7, "Delirium Monsters in Map have #% increased Pack Size")),
    ];

    /// <summary>
    /// Gets the stats of jewels as the game data calls them, to know how high they go.
    /// </summary>
    public static IReadOnlyList<string> JewelMods { get; } =
    [
        "JewelCastSpeed", "JewelCriticalDamage", "JewelSpellCriticalChance", "JewelSpellCriticalDamage", "JewelSpellDamage", "JewelCriticalChance", "JewelAttackSpeed", "JewelAttackCriticalDamage", "JewelAttackCriticalChance",
        "JewelAttackDamage", "JewelBowSpeed", "JewelProjectileDamage", "JewelChainFromTerrain", "JewelBowDamage", "JewelQuiverEffect", "JewelMinionAttackandCastSpeed", "JewelMinionDamage", "JewelMinionCriticalMultiplier",
        "JewelMinionCriticalChance", "JewelMinionArea", "JewelMinionResistances", "JewelEnergyShield", "JewelEnergyShieldDelay", "JewelEnergyShieldRecharge", "JewelFocusEnergyShield", "JewelElementalDamage",
        "JewelFirePenetration", "JewelColdPenetration", "JewelLightningPenetration", "JewelShockEffect",
    ];

    /// <summary>
    /// Gets the best bases without the runeforged ones, which nearly nobody has.
    /// </summary>
    public static IReadOnlyDictionary<string, ClassLimit> Limits { get; } = new Dictionary<string, ClassLimit>(StringComparer.OrdinalIgnoreCase)
    {
        ["Bows"] = new(70, 1.2),
        ["Crossbows"] = new(88, 1.4),
        ["Spears"] = new(70, 1.4),
        ["Quarterstaves"] = new(114, 1.4),
        ["Talismans"] = new(115, 1.1),
        ["Daggers"] = new(36.5, 1.9),
        ["Claws"] = new(51, 1.65),
        ["Flails"] = new(48.5, 1.45),
        ["One Hand Axes"] = new(53, 1.5),
        ["One Hand Maces"] = new(75, 1.45),
        ["One Hand Swords"] = new(72.5, 1.35),
        ["Two Hand Axes"] = new(92.5, 1.2),
        ["Two Hand Maces"] = new(135, 1.1),
        ["Two Hand Swords"] = new(135.5, 1),
        ["Traps"] = new(73.5, 1.5),
        ["Body Armours"] = new(Armour: 570, Evasion: 519, EnergyShield: 171),
        ["Boots"] = new(Armour: 280, Evasion: 255, EnergyShield: 83),
        ["Gloves"] = new(Armour: 187, Evasion: 170, EnergyShield: 54),
        ["Helmets"] = new(Armour: 374, Evasion: 340, EnergyShield: 109),
        ["Foci"] = new(EnergyShield: 91),
        ["Tower Shields"] = new(Armour: 264),
        ["Bucklers"] = new(Evasion: 192),
        ["Targes"] = new(Armour: 264, Evasion: 240),
        ["Crest Shields"] = new(Armour: 264, EnergyShield: 73),
    };

    private static BuyerWish Wish(string name, double weight, params string[] stats) => new(name, weight, WishSum.Best, stats);

    private static BuyerWish Damage(WishSum kind) => new("damage", 3, kind, []);

    private static BuyerWish Defences(double weight) => new("defences", weight, WishSum.Defences, []);

    private static BuyerWish SpellLevels(double weight) => new("levels", weight, WishSum.Levels, ["# to Level of all Spell Skills", "# to Level of all Fire Skills", "# to Level of all Cold Skills", "# to Level of all Lightning Skills", "# to Level of all Chaos Skills", "# to Level of all Physical Skills"]);

    private static BuyerWish[] Attacks() =>
    [
        Wish("levels", 0.7, "# to Level of all Melee Skills", "# to Level of all Projectile Skills", "# to Level of all Attack Skills"),
        Wish("critical chance", 0.55, "#% increased Critical Hit Chance"),
        Wish("critical damage", 0.55, "#% to Critical Damage Bonus"),
        Wish("extra projectiles", 0.8, "Bow Attacks have #% Surpassing chance to fire an additional Projectile", "Loads an additional bolt", "Grenade Skills Fire an additional Projectile"),
        Wish("extra damage", 0.6, "Gain #% of Damage as Extra Fire Damage", "Gain #% of Damage as Extra Cold Damage", "Gain #% of Damage as Extra Lightning Damage", "Gain #% of Damage as Extra Physical Damage"),
    ];

    /// <summary>
    /// What nearly every character needs somewhere.
    /// </summary>
    private static BuyerWish[] Protection(double life, double resistance) =>
    [
        Wish("life", life, "# to maximum Life"),
        .. Resistances(resistance),
    ];

    private static BuyerWish[] Resistances(double weight) =>
    [
        Wish("fire resistance", weight, "#% to Fire Resistance"),
        Wish("cold resistance", weight, "#% to Cold Resistance"),
        Wish("lightning resistance", weight, "#% to Lightning Resistance"),
        Wish("chaos resistance", weight * 1.05, "#% to Chaos Resistance"),
        Wish("all resistances", weight * 1.3, "#% to all Elemental Resistances"),
    ];

    private static ItemUse AmuletFor(string buyers, string levels, params BuyerWish[] own) => new(buyers, ["Amulets"],
    [
        Wish("levels", 1.7, levels) with { SellsAlone = true },
        .. own,
        Wish("spirit", 0.8, "# to Spirit"),
        Wish("energy shield", 0.6, "#% increased maximum Energy Shield"),
        Wish("life", 0.5, "# to maximum Life", "#% increased maximum Life"),
        .. Resistances(0.4),
        Wish("attributes", 0.35, "# to all Attributes"),
    ])
    {
        Must = "levels",
        WithoutMust = 0.5,
    };

    private static ItemUse Tablet(string buyers, string must, params BuyerWish[] own) => new(buyers, [KnownStats.Tablets],
    [
        .. own,
        Wish("extra modifiers", 1, "Map has # additional random Modifiers", "Map has # additional random Modifier"),
        Wish("rare monsters", 0.8, "Map has #% increased number of Rare Monsters"),
        Wish("monster rarity", 0.7, "Map has #% increased Monster Rarity"),
        Wish("item rarity", 0.8, "#% increased Rarity of Items found in Map"),
        Wish("strong monsters", 0.7, "Monsters have #% increased Effectiveness"),
        Wish("pack size", 0.4, "#% increased Pack Size in Map"),
    ])
    {
        Must = must,
        WithoutMust = 0.45,
        Dream = 3,
    };

    private static ItemUse Jewel(string buyers, params string[] stats) => new(buyers, ["Jewels"], stats.Select((x, i) => Wish(GetJewelName(x), i < 3 ? 1 : 0.8, x)).ToList()) { Dream = 4 };

    private static string GetJewelName(string stat)
    {
        var isAround = stat.StartsWith(KnownStats.Radius, StringComparison.Ordinal);
        var name = StatName.Get(isAround ? stat[KnownStats.Radius.Length..] : stat).ToLowerInvariant().Replace("critical hit chance", "critical chance").Replace("critical damage bonus", "critical damage");
        return isAround ? $"{name} from passives around it" : name;
    }
}
