namespace Sidekick.Modules.Items.Search;

/// <summary>
/// Everything the search helper can look for. The texts are those of the English game, as short as they can be without finding something else.
/// </summary>
public static class SearchCatalog
{
    /// <summary>
    /// Gets the sections for a kind of items.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public static IReadOnlyList<SearchSection> Get(SearchKind kind) => kind switch
    {
        SearchKind.Waystones => Waystones,
        SearchKind.Tablets => Tablets,
        _ => Gear,
    };

    private static SearchSection Rarity { get; } = new("Rarity", SearchMode.OneOf,
    [
        new("normal", "Normal", "y: n"), new("magic", "Magic", "y: m"), new("rare", "Rare", "y: r"), new("unique", "Unique", "y: u"),
    ]);

    private static IReadOnlyList<SearchSection> Gear { get; } =
    [
        Rarity,
        new("Kind of item", SearchMode.OneOf,
        [
            new("helmet", "Helmet", "s: helm"), new("body", "Body armour", "s: body"), new("gloves", "Gloves", "s: glo"), new("boots", "Boots", "s: boot"),
            new("belt", "Belt", "s: belt"), new("ring", "Ring", "s: ring"), new("amulet", "Amulet", "s: amu"), new("jewel", "Jewel", "s: jew"),
            new("charm", "Charm", "s: char"), new("life-flask", "Life flask", "s: life"), new("mana-flask", "Mana flask", "s: mana"),
            new("shield", "Shield", "s: shi"), new("buckler", "Buckler", "s: buc"), new("focus", "Focus", "s: foc"), new("quiver", "Quiver", "s: qui"),
            new("bow", "Bow", "s: bow"), new("crossbow", "Crossbow", "s: cro"), new("wand", "Wand", "s: wan"), new("staff", "Staff", "s: sta"),
            new("sceptre", "Sceptre", "s: sce"), new("quarterstaff", "Quarterstaff", "s: qua"), new("spear", "Spear", "s: spe"), new("talisman", "Talisman", "s: tal"),
            new("dagger", "Dagger", "s: dag"), new("claw", "Claw", "s: cla"), new("flail", "Flail", "s: fla"), new("trap", "Trap", "s: tra"),
            new("mace", "One hand mace", "s: one hand m"), new("sword", "One hand sword", "s: one hand s"), new("axe", "One hand axe", "s: one hand a"),
            new("great-mace", "Two hand mace", "s: two hand m"), new("great-sword", "Two hand sword", "s: two hand s"), new("great-axe", "Two hand axe", "s: two hand a"),
        ]) { IsFolded = true },
        new("Speed", SearchMode.AnyOrAll,
        [
            Percent("movement", "Movement speed", "% increased mov", 35, 5, 10),
            Percent("attack-speed", "Attack speed", "% increased attack s", 40, 5, null),
            Percent("cast-speed", "Cast speed", "% increased cast", 60, 5, null),
        ]),
        new("Skill levels", SearchMode.AnyOrAll,
        [
            Level("any-level", "Any skills", " to level of all"),
            Level("spell-level", "Spells", " to level of all sp"),
            Level("minion-level", "Minions", " to level of all minion"),
            Level("projectile-level", "Projectiles", " to level of all projectile"),
            Level("melee-level", "Melee", " to level of all mel"),
            Level("attack-level", "Attacks", " to level of all attack"),
            Level("fire-level", "Fire", " to level of all fire (sp|sk)", "level of all fire (sp|sk)"),
            Level("cold-level", "Cold", " to level of all cold"),
            Level("lightning-level", "Lightning", " to level of all lightning (sp|sk)", "level of all lightning (sp|sk)"),
            Level("chaos-level", "Chaos", " to level of all chaos"),
            Level("physical-level", "Physical", " to level of all physical"),
        ]),
        new("Resistance", SearchMode.AnyOrAll,
        [
            Percent("fire-res", "Fire", "% to fire (a|r)", 60, 5, null),
            Percent("cold-res", "Cold", "% to (fire and )?cold (a|r)", 60, 5, null),
            Percent("lightning-res", "Lightning", "% to ([a-z]+ and )?lightning (a|r)", 60, 5, null),
            Percent("chaos-res", "Chaos", "% to ([a-z]+ and )?chaos r", 40, 5, null),
            Percent("all-res", "All elements", "% to all ele", 30, 5, null),
        ]),
        new("Life and defence", SearchMode.AnyOrAll,
        [
            Amount("life", "Life", " to maximum life", 250, 10, null),
            Amount("mana", "Mana", " to maximum mana", 250, 10, null),
            Amount("spirit", "Spirit", " to spirit", 100, 5, null) with { AnyText = @"\d to spirit" },
            Amount("energy-shield", "Energy shield", " to maximum energy", 250, 10, null),
            Percent("more-energy-shield", "% Energy shield", "% increased [a-z, ]*energy shield", 200, 10, null),
            Amount("armour", "Armour", " to armour", 400, 10, null) with { AnyText = @"\d to armour" },
            Percent("more-armour", "% Armour", "% increased armour", 200, 10, null),
            Amount("evasion", "Evasion", " to (armour and )?evasion", 400, 10, null) with { AnyText = @"\d to (armour and )?evasion" },
            Percent("more-evasion", "% Evasion", "% increased [a-z, ]*evasion", 200, 10, null),
        ]),
        new("Attributes", SearchMode.AnyOrAll,
        [
            Amount("strength", "Strength", " to strength", 60, 5, null),
            Amount("dexterity", "Dexterity", " to (strength and )?dexterity", 60, 5, null),
            Amount("intelligence", "Intelligence", " to ([a-z]+ and )?intelligence", 60, 5, null),
            Amount("all-attributes", "All attributes", " to all attributes", 40, 5, null),
        ]),
        new("Damage", SearchMode.AnyOrAll,
        [
            new("adds-physical", "Adds physical", @"\d physical damage"),
            new("adds-fire", "Adds fire", @"\d fire damage"),
            new("adds-cold", "Adds cold", @"\d cold damage"),
            new("adds-lightning", "Adds lightning", @"\d lightning damage"),
            Percent("more-physical", "% Physical", "% increased physical", 200, 10, null),
            Percent("more-spell", "% Spell damage", "% increased spell damage", 200, 10, null),
            Percent("more-elemental", "% Elemental", "% increased elemental damage", 200, 10, null),
            Percent("more-minion", "% Minion damage", @"% increased damage\b", 200, 10, null) with { Before = "minions deal ", AnyText = @"minions deal \d" },
            Percent("extra-damage", "Damage as extra", "% of damage as extra", 100, 5, null),
            Percent("crit-chance", "Crit chance", "% increased critical hit", 100, 5, null),
            Percent("crit-damage", "Crit damage", "% (increased )?critical damage", 100, 5, null) with { AnyText = "critical damage" },
        ]),
        new("Other", SearchMode.AnyOrAll,
        [
            Percent("rarity-found", "Rarity of items", "% increased rarity", 60, 5, null),
            new("socket", "Has a socket", "sockets: s"),
            new("two-sockets", "2 sockets", "sockets: s s"),
            Percent("quality", "Quality", "%", 40, 5, null) with { Before = @"quality: \+", AnyText = "quality: " },
        ]),
        new("Must have", SearchMode.All,
        [
            new("item-level", "Item level", string.Empty) { Before = "item level: ", Most = 99, Step = 1, Suggested = 82 },
        ]),
        new("Hide", SearchMode.None,
        [
            new("corrupted", "Corrupted", "corrupted$"), new("unidentified", "Unidentified", "unidentified"), new("quivers", "Quivers", "s: qui"),
            new("flasks", "Flasks and charms", "s: life|s: mana|s: char"),
        ]),
    ];

    /// <summary>
    /// The rewards of a waystone are one line each at its top. The mods that make it dangerous are further down.
    /// </summary>
    private static IReadOnlyList<SearchSection> Waystones { get; } =
    [
        new("At least", SearchMode.All,
        [
            new("tier", "Tier", string.Empty) { Before = @"\(tier ", Most = 16, Suggested = 15 },
            Reward("item-rarity", "Item rarity", @"item rarity: \+", 200, 5, 30),
            Reward("pack-size", "Pack size", @"pack size: \+", 100, 2, 15),
            Reward("monster-rarity", "Monster rarity", @"monster rarity: \+", 300, 10, 50),
            Reward("effectiveness", "Monster effectiveness", @"effectiveness: \+", 200, 5, 30),
            Reward("drop-chance", "Waystone drop chance", @"drop chance: \+", 400, 10, 100),
            new("revives", "Revives", string.Empty) { Before = "available: ", Most = 6, Suggested = 1 },
        ]),
        new("Never", SearchMode.None, [.. AreaInformation.WaystoneMods.All.Select(mod => new SearchOption(mod.Id, mod.Label, mod.Pattern) { IsDangerous = mod.IsDangerous })])
        {
            Hint = "Tap what your build can't handle. Those with a skull often kill.",
        },
        new("Hide", SearchMode.None,
        [
            new("corrupted", "Corrupted", "corrupted$"), new("normal-waystone", "Normal ones", "y: n"), new("unidentified", "Unidentified", "unidentified"),
        ]),
    ];

    private static IReadOnlyList<SearchSection> Tablets { get; } =
    [
        new("Kind of tablet", SearchMode.OneOf,
        [
            new("abyss", "Abyss", "abyss tab"), new("breach", "Breach", "breach tab"), new("delirium", "Delirium", "delirium tab"),
            new("expedition", "Expedition", "expedition tab"), new("irradiated", "Irradiated", "irradiated tab"), new("overseer", "Overseer", "overseer tab"),
            new("ritual", "Ritual", "ritual tab"), new("temple", "Temple", "temple tab"),
        ]),
        new("Loot", SearchMode.AnyOrAll,
        [
            Percent("map-quantity", "Quantity of items", "% increased quantity of items", 40, 1, null),
            Percent("map-rarity", "Rarity of items", "% increased rarity of items", 60, 1, null),
            Percent("map-gold", "Gold", "% increased gold", 60, 5, null),
            Percent("map-waystones", "Waystones", "% increased quantity of way", 80, 5, null),
            Percent("map-experience", "Experience", "% increased experience", 40, 1, null),
        ]),
        new("Monsters", SearchMode.AnyOrAll,
        [
            Percent("map-pack-size", "Pack size", "% increased pack size in", 40, 1, null),
            Percent("map-monster-rarity", "Monster rarity", "% increased monster rarity", 60, 5, null),
            Percent("map-magic", "Magic monsters", "% increased magic monsters", 100, 5, null),
            Percent("map-rare", "Rare monsters", "% increased number of rare m", 100, 5, null),
            Percent("map-effectiveness", "Monster effectiveness", "% increased effectiveness", 60, 5, null),
        ]),
        new("Extras in the map", SearchMode.AnyOrAll,
        [
            new("map-essence", "Essences", "essence"), new("map-shrine", "Shrines", "shrine"), new("map-strongbox", "Strongboxes", "strongbox"),
            new("map-spirit", "Azmeri spirits", "azmeri"), new("map-exile", "Rogue exiles", "rogue exile"), new("map-circle", "Summoning circles", "summoning circle"),
            new("map-chest", "Rare chests", "rare chest"),
        ]),
        new("At least", SearchMode.All,
        [
            new("uses", "Uses left", " uses rem") { Most = 20, Suggested = 5 },
        ]),
        Rarity with { Title = "Rarity" },
    ];

    /// <summary>
    /// Gets the searches that come with the app.
    /// </summary>
    public static IReadOnlyList<SavedSearch> ReadyMade { get; } =
    [
        new("Movement speed boots", SearchKind.Gear, Choose(false, ("boots", null), ("movement", 10))),
        new("Good for leveling", SearchKind.Gear, Choose(false, ("movement", 10), ("fire-res", null), ("cold-res", null), ("lightning-res", null), ("life", 20), ("quivers", null), ("flasks", null))),
        new("+ skill levels", SearchKind.Gear, Choose(false, ("any-level", null))),
        new("Attack weapons", SearchKind.Gear, Choose(false, ("adds-physical", null), ("more-physical", 30), ("adds-lightning", null), ("adds-cold", null), ("adds-fire", null), ("quivers", null))),
        new("Rares to check", SearchKind.Gear, Choose(false, ("rare", null), ("item-level", 82), ("corrupted", null))),
        new("Good waystones", SearchKind.Waystones, Choose(false, ("item-rarity", 30), ("pack-size", 15))),
        new("Without deadly mods", SearchKind.Waystones, Choose(false, [.. AreaInformation.WaystoneMods.All.Where(x => x.IsDangerous).Select(x => (x.Id, (int?)null))])),
        new("Good tablets", SearchKind.Tablets, Choose(false, ("map-quantity", null), ("map-rarity", null), ("map-pack-size", null), ("map-rare", null))),
    ];

    /// <summary>
    /// Says in a few words what a search looks for.
    /// </summary>
    /// <param name="search">The search.</param>
    public static string Describe(SavedSearch search)
    {
        const int most = 5;
        var chosen = Get(search.Kind).SelectMany(section => section.Options.Where(x => search.Choices.Options.ContainsKey(x.Id)).Select(option => (section.Mode, option))).ToList();
        var wanted = chosen.Where(x => x.Mode != SearchMode.None).Select(x => search.Choices.Options[x.option.Id] is { } least && x.option.HasNumber ? $"{x.option.Label} {least}{x.option.Unit.Replace("+", string.Empty, StringComparison.Ordinal)}+" : x.option.Label).ToList();
        var unwanted = chosen.Where(x => x.Mode == SearchMode.None).Select(x => x.option.Label).ToList();
        var text = string.Join(", ", wanted.Take(most)) + (wanted.Count > most ? ", ..." : string.Empty);
        if (unwanted.Count == 0) return text;

        var without = unwanted.Count > 2 ? $"without {unwanted.Count} others" : $"without {string.Join(", ", unwanted).ToLowerInvariant()}";
        return text.Length > 0 ? $"{text}, {without}" : $"W{without[1..]}".Replace("others", "mods that often kill", StringComparison.Ordinal);
    }

    private static SearchChoices Choose(bool needsAll, params (string Id, int? Minimum)[] options) =>
        new() { NeedsAll = needsAll, Options = options.ToDictionary(x => x.Id, x => x.Minimum) };

    private static SearchOption Percent(string id, string label, string text, int most, int step, int? suggested) =>
        new(id, label, text) { Most = most, Step = step, Suggested = suggested, Unit = "%" };

    private static SearchOption Amount(string id, string label, string text, int most, int step, int? suggested) =>
        new(id, label, text) { Most = most, Step = step, Suggested = suggested };

    private static SearchOption Level(string id, string label, string text, string? anyText = null) =>
        new(id, label, text) { Most = 9, Unit = "+", AnyText = anyText };

    private static SearchOption Reward(string id, string label, string before, int most, int step, int suggested) =>
        new(id, label, "%") { Before = before, Most = most, Step = step, Suggested = suggested, Unit = "%", AnyText = before.TrimEnd('+', '\\') };
}
