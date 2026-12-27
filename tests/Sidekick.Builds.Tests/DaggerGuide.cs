using System.Text.Json;
using System.Text.Json.Nodes;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Tests;

/// <summary>
/// A page with the shape of the guide that the owner of this app follows: six variants with emojis in their names, ids that are not in the order of the
/// tabs, and a last variant that is only for rich players. Names of gems and items are those of the guide, its texts are made up.
/// </summary>
internal static class DaggerGuide
{
    public const string Url = "https://mobalytics.gg/poe-2/builds/test-shadow-daggers";

    public const string SearchString = "adds|nt sp|lee sk|ed phys|all ele|ax lif";

    /// <summary>The variants in the order of the tabs.</summary>
    public static readonly (string Id, string Name)[] Variants =
    [
        ("0", "🔰Start Here"),
        ("5", "🔰Lvl 22-32"),
        ("1", "🔰Lvl 33-40"),
        ("2", "🔰Lvl 41-Maps"),
        ("3", "⭐Maps"),
        ("4", "💀Overkill"),
    ];

    /// <summary>The skills of the last variant: level, weapon set, spirit and supports.</summary>
    public static readonly (string Name, int? Level, int Set, int? Spirit, string[] Supports)[] OverkillSkills =
    [
        ("Whirling Blades", 21, 1, null, ["Ricochet II", "Fork", "Brutality II", "Retreat III", "Inner Rage"]),
        ("Viper Strike", 21, 2, null, ["Deadly Poison II", "Excision", "Escalating Poison", "Swift Affliction II", "Tacati's Ire"]),
        ("Ethereal Knives", 21, 1, null, ["Brutality II", "Longshot II", "Deliberation", "Heavy Projectiles II", "Heft"]),
        ("Blade Vortex", 21, 1, null, ["Excision", "Hit and Run", "Durability II", "Uul-Netol's Embrace", "Momentum"]),
        ("Shroud", 1, 1, null, ["Conceal", "Second Wind III", "Beguiling Shades", "Deatheater", "Impale"]),
        ("Batwing Brume", null, 1, null, ["Magnified Area II", "Second Wind III", "Cooldown Recovery II", "Brutality II", "Chaos Attunement"]),
        ("Eclipse", 21, 0, null, ["Glorious Carnage", "Reprieve", "Efficiency II", "Rapid Casting II"]),
        ("Blasphemy", 12, 0, null, ["Repulsion", "Magnified Area II", "Focused Curse", "Pin", "Stun II"]),
        ("Herald of Blood", 12, 0, 30, ["Magnified Area II", "Mana Leech", "Life Leech III", "Physical Mastery", "Bone Shrapnel"]),
        ("Remnants of Kalguur", 20, 0, 30, ["Abundant Remnants II", "Harmonic Remnants II", "Remnant Potency II", "Khatal's Rejuvenation"]),
    ];

    /// <summary>Gear of the last variant in the author's order: slot, weapon set, name.</summary>
    public static readonly (string Slot, int Set, string Name, bool IsUnique)[] OverkillGear =
    [
        ("gloves", 0, "Sine Aequo", true),
        ("amulet", 0, "Solar Amulet", false),
        ("leftRing", 0, "Amethyst Ring", false),
        ("rightRing", 0, "Prismatic Ring", false),
        ("mainHand", 1, "Belmund's Bane", true),
        ("boots", 0, "Daggerfoot Shoes", false),
        ("offHand", 1, "Midnight Dirk", false),
        ("helmet", 0, "Jade Tiara", false),
        ("offHand", 2, "Cinquedea", false),
        ("belt", 0, "Mageblood", true),
        ("body", 0, "Reckoner Jacket", false),
    ];

    /// <summary>Imports the page, after a change of its data.</summary>
    /// <param name="change">Changes the document, like leaving something out.</param>
    public static BuildGuide Import(Action<JsonObject>? change = null)
    {
        var document = CreateDocument();
        change?.Invoke(document);
        var result = Fakes.CreateImporter().ImportPage(Url, CreatePage(document));
        if (!result.IsSuccess) throw new InvalidOperationException(result.Message);

        return result.Guide!;
    }

    /// <summary>The page as a browser saves it.</summary>
    /// <param name="document">The data of the guide.</param>
    public static string CreatePage(JsonObject document) => """
        <html><head><link rel="canonical" href="URL"></head><body><h1>PoE 2 Test Daggers</h1>
        <script>window.__PRELOADED_STATE__={"poe2State":{"apollo":{"graphqlV2":{"queries":[{"state":{"data":[{"game":{"documents":{"userGeneratedDocumentBySlug":{"data":DOCUMENT}}}}]}}]}}}};</script></body></html>
        """.Replace("URL", Url).Replace("DOCUMENT", document.ToJsonString());

    /// <summary>The data of a variant.</summary>
    /// <param name="document">The data of the guide.</param>
    /// <param name="id">The id of the variant.</param>
    public static JsonObject GetVariant(JsonObject document, string id) => document["data"]!["buildVariants"]!["values"]!.AsArray().Select(x => x!.AsObject()).First(x => x["id"]!.ToString() == id);

    /// <summary>The data of the guide.</summary>
    public static JsonObject CreateDocument()
    {
        var content = new JsonArray
        {
            new JsonObject
            {
                ["id"] = "tabs",
                ["__typename"] = "NgfDocumentCmWidgetContentVariantsV1",
                ["data"] = new JsonObject
                {
                    ["childrenVariants"] = new JsonArray(Variants.Select(x => (JsonNode)new JsonObject
                    {
                        ["id"] = x.Id,
                        ["title"] = x.Name,
                        ["description"] = new JsonObject
                        {
                            ["value"] = Lexical(Paragraph(Text($"Intro of {x.Name}. {(x.Id == "4" ? "Nothing in here is needed." : "")}"))),
                        },
                        ["childrenIds"] = new JsonArray($"gear-{x.Id}", $"text-{x.Id}", $"gems-{x.Id}", $"rotation-{x.Id}", $"tree-{x.Id}"),
                    }).ToArray()),
                },
            },
            Widget("overview", "NgfDocumentCmWidgetRichTextSimplifiedV2", "Overview", "simplifiedContent", Lexical(
                Heading("Loot filters"),
                Paragraph(Text("Use the "), Link("https://pathofexile2.com/my-account/item-filters/AAAA1111", "leveling filter"), Text(" first, then the "), Link("https://pathofexile2.com/my-account/item-filters/BBBB2222", "strict one"), Text(".")),
                Heading("Vendor search"),
                Paragraph(Text("Paste this into the search of a vendor:")),
                Paragraph(Text($"\"{SearchString}\"")))),
            Widget("strengths", "NgfDocumentCmWidgetStrengthsWeaknessesV1", null, "strengths", Lexical(Item("Fast"), Item("One button"))),
        };

        foreach (var (id, name) in Variants)
        {
            content.Add(Widget($"gear-{id}", "Poe2DocumentUgWidgetEquipmentV1", null, "description", Lexical(
                Paragraph(Text("Mageblood: take flasks of one kind, Diamond first and Silver after that.")),
                Paragraph(Text($"Gear of {name}.")))));
            content.Add(Widget($"text-{id}", "NgfDocumentCmWidgetRichTextSimplifiedV2", "Itemization", "simplifiedContent", Lexical(Item("Boots: Movement Speed > Resists > Life"), Item("Life is good."))));
            content.Add(Widget($"gems-{id}", "Poe2DocumentUgWidgetSkillGemsV1", null, "description", Lexical(Paragraph(Text("Level the blades first.")))));
            content.Add(Widget($"rotation-{id}", "NgfDocumentCmWidgetRichTextSimplifiedV2", "Skill rotation", "simplifiedContent", Lexical(Heading("Clear"), Paragraph(Text("Throw blades.")), Heading("Bosses"), Paragraph(Text("Strike, then vortex.")))));
            content.Add(Widget($"tree-{id}", "Poe2DocumentUgWidgetPassiveTreeV1", null, "description", Lexical(
                Paragraph(Text("Ascendancy Node Order: Maligaro's Workshop, Expert Planning")),
                Paragraph(Text("For Pale Sovereign's Demand: Lesser Impact Affinity, Moderate Virulence Affinity")),
                Paragraph(Text("For Prism of Belief: Levels to Whirling Blades")))));
        }

        // The site keeps the variants in the order they were made, which is not the one of the tabs.
        return new JsonObject
        {
            ["id"] = "b1330f58",
            ["type"] = "builds",
            ["slugifiedName"] = "test-shadow-daggers",
            ["author"] = new JsonObject { ["name"] = "Tester" },
            ["tags"] = new JsonObject
            {
                ["data"] = new JsonArray(Tag("class", "Shadow"), Tag("ascendancy", "Infiltrator"), Tag("patch", "1.0")),
            },
            ["content"] = content,
            ["data"] = new JsonObject
            {
                ["name"] = "[1.0] TEST VIPER - Daggers ONLY",
                ["pobCode"] = null,
                ["questRewards"] = new JsonObject { ["quests"] = new JsonArray() },
                ["buildVariants"] = new JsonObject
                {
                    ["values"] = new JsonArray(Variants.OrderBy(x => x.Id, StringComparer.Ordinal).Select((x, i) => (JsonNode)CreateVariant(x.Id, Array.FindIndex(Variants, v => v.Id == x.Id))).ToArray()),
                },
            },
        };
    }

    private static JsonObject CreateVariant(string id, int place)
    {
        var isOverkill = id == "4";
        var skills = isOverkill ? OverkillSkills : OverkillSkills.Take(3 + place).Select(x => x with { Supports = x.Supports.Take(1 + place / 2).ToArray() }).ToArray();
        var gear = isOverkill ? OverkillGear : OverkillGear.Where(x => !x.IsUnique).Take(3 + place).ToArray();
        var passives = Sample.GetNearest("Shadow", 20 + place * 20);
        var equipment = new JsonObject
        {
            ["priorityList"] = new JsonArray(gear.Select(x => (JsonNode)new JsonObject
            {
                ["name"] = x.Name,
                ["type"] = x.Slot,
                ["slug"] = "x",
                ["description"] = null,
                ["notes"] = null,
                ["tradeLink"] = $"https://www.pathofexile.com/trade2/search/poe2/Test/{x.Name.Length}",
            }).ToArray()),
            ["flask1"] = Entry("Ultimate Life Flask", false),
            ["flask2"] = Entry("Melting Maelstrom", true),
            ["charm1"] = Entry("Golden Charm", false),
            ["charm2"] = Entry("Silver Charm", false),
            ["charm3"] = null,
            ["extraRing"] = null,
        };
        foreach (var item in gear)
        {
            var entry = Entry(item.Name, item.IsUnique);
            if (item.Slot == "amulet") entry["anointment"] = new JsonObject { ["slug"] = "anointment-ire_ire_guilt_remorseless" };
            if (item.Slot == "body") entry["runes"] = new JsonArray(new JsonObject { ["slug"] = "soulcore-runefire" }, new JsonObject { ["slug"] = "soulcore-runefire" });
            if (item.Set == 0)
            {
                equipment[item.Slot] = entry;
                continue;
            }

            if (equipment[item.Slot] is not JsonObject sets) equipment[item.Slot] = sets = new JsonObject { ["set1"] = null, ["set2"] = null };
            sets[$"set{item.Set}"] = entry;
        }

        return new JsonObject
        {
            ["id"] = id,
            ["genericBuilder"] = new JsonObject { ["slots"] = null },
            ["skillGems"] = new JsonObject
            {
                ["gems"] = new JsonArray(skills.Select(x => (JsonNode)CreateSkill(x.Name, x.Level, x.Set, x.Spirit, x.Supports)).ToArray()),
                ["priorityGems"] = new JsonArray(skills.Take(3).Select(x => (JsonNode)new JsonObject { ["gemSlug"] = GetSlug(x.Name), ["name"] = x.Name, ["parentActiveSkillGemSlug"] = null }).ToArray()),
                ["spiritBudget"] = 150,
            },
            ["equipment"] = equipment,
            ["passiveTree"] = new JsonObject
            {
                ["mainTree"] = new JsonObject { ["selectedSlugs"] = new JsonArray(passives.Select(x => (JsonNode)$"node-{x}").ToArray()), ["priorityList"] = new JsonArray() },
                ["set1Tree"] = null,
                ["set2Tree"] = null,
                ["ascendancyTree"] = new JsonObject { ["selectedSlugs"] = new JsonArray("node-45406", "node-4991", "node-29322", "node-36668", "node-58418") },
                ["attributeNodes"] = null,
                ["jewels"] = isOverkill
                    ? new JsonArray(Jewel("jewel-uniquejewel-pale-sovereign-s-demand", true), Jewel("jewel-uniquejewel-prism-of-belief", true), Jewel("jewel-jeweldex", false), Jewel("jewel-jeweldex", false))
                    : null,
            },
            ["customTrees"] = null,
        };
    }

    private static JsonObject CreateSkill(string name, int? level, int set, int? spirit, string[] supports)
    {
        var result = new JsonObject
        {
            ["activeSkill"] = new JsonObject { ["gemSlug"] = GetSlug(name), ["name"] = name, ["level"] = level },
            ["subSkills"] = new JsonArray(supports.Select(x => (JsonNode)new JsonObject { ["gemSlug"] = GetSlug(x), ["name"] = x }).ToArray()),
        };
        if (set > 0) result["weaponSet"] = $"SET_{set}";
        if (spirit != null) result["spirit"] = spirit;
        return result;
    }

    /// <summary>The site uses the names of the game's data, which stay when a gem gets a new name.</summary>
    private static string GetSlug(string name) => name == "Remnant Potency II" ? "supportbrandnewplayertwo" : Fakes.GameData.FindGem(name)?.EffectId.ToLowerInvariant() ?? throw new InvalidOperationException(name);

    private static JsonObject Entry(string name, bool isUnique) => new()
    {
        ["commonItem"] = new JsonObject
        {
            ["slug"] = "x",
            ["isUnique"] = isUnique,
            ["name"] = name,
            ["explicitDescriptions"] = new JsonArray(new JsonObject { ["description"] = "+(80-99) to maximum Life", ["mustHave"] = true }, new JsonObject { ["description"] = "+(20-30)% to Fire Resistance" }),
        },
        ["runes"] = null,
        ["anointment"] = null,
    };

    private static JsonObject Jewel(string slug, bool isUnique) => new()
    {
        ["isUnique"] = isUnique,
        ["jewelSlug"] = slug,
        ["nodeSlug"] = "node-31683",
        ["prefixSlugs"] = isUnique ? null : new JsonArray("JewelAccuracy"),
        ["suffixSlugs"] = null,
    };

    private static JsonObject Tag(string group, string name) => new() { ["groupSlug"] = group, ["name"] = name };

    private static JsonObject Widget(string id, string type, string? title, string field, JsonNode text) => new()
    {
        ["id"] = id,
        ["__typename"] = type,
        ["data"] = new JsonObject { ["title"] = title, [field] = text },
    };

    public static JsonObject Lexical(params JsonNode[] children) => new() { ["root"] = Node("root", children) };

    public static JsonObject Paragraph(params JsonNode[] children) => Node("paragraph", children);

    public static JsonObject Heading(string text) => Node("heading", Text(text));

    public static JsonObject Item(string text) => Node("listitem", Text(text));

    public static JsonObject Text(string text) => new() { ["type"] = "text", ["text"] = text };

    public static JsonObject Link(string url, string text)
    {
        var result = Node("link", Text(text));
        result["url"] = url;
        return result;
    }

    private static JsonObject Node(string type, params JsonNode[] children) => new() { ["type"] = type, ["children"] = new JsonArray(children) };
}
