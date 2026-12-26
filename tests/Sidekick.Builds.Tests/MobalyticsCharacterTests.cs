using System.Net;
using System.Text.Json;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Import;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

/// <summary>
/// What the page shows as text follows a real page. How the site keeps the rest isn't known, so both likely ways are here.
/// </summary>
public class MobalyticsCharacterTests
{
    private const string Url = "https://mobalytics.gg/poe-2/profile/tester/characters/TestShadow";

    /// <summary>What the script reads from the text of the page.</summary>
    private const string Shown = """
        {
          "header": [ "TestShadow", "Master at Arms", "Level 42", "Standard", "Updated", "3 days ago" ],
          "stats": { "Attributes": "Str 121 Dex 88 Int 1,054", "Spirit": "160", "Life": "2,101" },
          "gems": [
            { "name": "Contagion", "supports": [ "supportunleashplayer", "supportrapidattacksplayer" ] },
            { "name": "Herald of Ice", "supports": [] } ]
        }
        """;

    /// <summary>The way the site's own build planner writes it.</summary>
    private const string Planner = """
        {
          "name": "TestShadow",
          "level": 42,
          "snapshot": {
            "skillGems": { "gems": [
              { "activeSkill": { "gemSlug": "contagionplayer", "level": 12 }, "subSkills": [ { "gemSlug": "supportunleashplayer" }, { "gemSlug": "supportrapidattacksplayer" } ] },
              { "activeSkill": { "gemSlug": "heraldoficeplayer", "level": 9 }, "subSkills": [] } ] },
            "passiveTree": {
              "mainTree": { "selectedSlugs": [ "node-59779" ] },
              "set2Tree": { "selectedSlugs": [ "node-4" ] } },
            "equipment": {
              "mainHand": {
                "set1": { "commonItem": { "name": "Shortsword", "explicitDescriptions": [ "Adds 5 to 9 Physical Damage" ] } },
                "set2": { "commonItem": { "name": "Withered Wand", "explicitDescriptions": [ "50% increased Spell Damage" ] } } },
              "leftRing": { "commonItem": { "name": "Gold Ring", "implicitDescriptions": [ "10% increased Rarity of Items found" ], "explicitDescriptions": [ "+30 to maximum Life" ] } } }
          }
        }
        """;

    /// <summary>The way the game's own API writes it.</summary>
    private const string Game = """
        {
          "id": "1",
          "name": "TestShadow",
          "class": "Master at Arms",
          "level": 42,
          "equipment": [
            { "inventoryId": "Weapon", "name": "Doom Bite", "typeLine": "Shortsword", "baseType": "Shortsword", "rarity": "Rare", "ilvl": 40,
              "properties": [ { "name": "[Quality]", "values": [ [ "+20%", 1 ] ] } ],
              "sockets": [ { "group": 0 } ], "runeMods": [ "20% increased [Physical] Damage" ],
              "explicitMods": [ "Adds 5 to 9 [Physical|Physical] Damage" ] },
            { "inventoryId": "Weapon2", "name": "", "typeLine": "Withered Wand", "baseType": "Withered Wand", "rarity": "Magic", "ilvl": 12, "explicitMods": [ "50% increased Spell Damage" ] },
            { "inventoryId": "Ring2", "name": "Rune Loop", "typeLine": "Gold Ring", "baseType": "Gold Ring", "rarity": "Rare", "ilvl": 33, "implicitMods": [ "10% increased Rarity of Items found" ], "explicitMods": [ "+30 to maximum Life" ] } ],
          "skills": [
            { "typeLine": "Contagion", "baseType": "Contagion", "properties": [ { "name": "Level", "values": [ [ "12", 0 ] ] } ], "socketedItems": [ { "typeLine": "Unleash" } ] },
            { "typeLine": "Herald of Ice", "baseType": "Herald of Ice", "properties": [ { "name": "Level", "values": [ [ "9 (Max)", 0 ] ] } ] } ],
          "passives": { "hashes": [ 59779, 4 ], "specialisations": { "set2": [ 4 ] } }
        }
        """;

    private static string Page(string state, string shown = Shown, string loaded = Url) => $$"""{ "sidekick": 1, "url": "{{Url}}", "loaded": "{{loaded}}", "title": "TestShadow", "character": {{shown}}, "state": {{state}} }""";

    [Theory]
    [InlineData(Planner)]
    [InlineData(Game)]
    public void Everything_IsRead(string state)
    {
        var result = Fakes.CreateImporter().ImportCharacterPage(Url, Page($$"""{ "apollo": { "characters": [ {{state}} ] } }"""));

        Assert.True(result.IsSuccess, result.Message);
        var character = result.Character!;
        Assert.Equal("TestShadow", character.Name);
        Assert.Equal(Url, character.Url);
        Assert.Equal("3 days ago", character.Updated);
        Assert.Equal("Master at Arms", character.Ascendancy);
        Assert.Equal("Duelist", character.ClassName);
        Assert.Equal(42, character.Level);
        Assert.Equal(new AttributeValues(121, 88, 1054), character.Attributes);
        Assert.Equal(160, character.Spirit);
        Assert.Empty(character.Warnings);

        Assert.Equal(new Dictionary<int, int> { [59779] = 0, [4] = 2 }, character.Passives.OrderByDescending(x => x.Key).ToDictionary(x => x.Key, x => x.Value));
        Assert.Contains(character.Gems, x => x is { Name: "Contagion", Level: 12, SkillName: null });
        Assert.Contains(character.Gems, x => x is { Name: "Herald of Ice", Level: 9 });
        Assert.Contains(character.Gems, x => x is { Name: "Unleash", SkillName: "Contagion" });

        Assert.Equal(3, character.Equipment.Count);
        Assert.Contains("Adds 5 to 9 Physical Damage", character.Equipment[GearSlot.Weapon1]);
        Assert.Contains("50% increased Spell Damage", character.Equipment[GearSlot.Weapon2]);
        var ring = character.Equipment.First(x => x.Key is GearSlot.Ring1 or GearSlot.Ring2).Value;
        Assert.Contains("Item Class: Rings", ring);
        Assert.Contains("10% increased Rarity of Items found (implicit)", ring);
        Assert.Contains("+30 to maximum Life", ring);
    }

    [Fact]
    public void Items_AreUnderstoodLikeCopiedOnes()
    {
        var character = Fakes.CreateImporter().ImportCharacterPage(Url, Page(Game)).Character!;
        var text = character.Equipment[GearSlot.Weapon1];

        Assert.StartsWith("Item Class: One Hand Swords\nRarity: Rare\nDoom Bite\nShortsword\n--------\nQuality: +20%", text);
        Assert.Contains("Sockets: S", text);
        Assert.Contains("Item Level: 40", text);
        Assert.Contains("20% increased Physical Damage", text);
        Assert.DoesNotContain("[", text);
    }

    [Fact]
    public void Text_IsEnough_WhenTheDataIsUnknown()
    {
        var result = Fakes.CreateImporter().ImportCharacterPage(Url, Page("""{ "x": { "name": "TestShadow", "blob": "H4sIAAAA" } }"""));

        Assert.True(result.IsSuccess);
        Assert.Equal(4, result.Character!.Gems.Count);
        Assert.Equal(42, result.Character.Level);
        Assert.Equal(["your gear", "your passives"], result.Character.Warnings);
        Assert.Contains("Not found on the page: your gear and your passives.", result.Message);
    }

    /// <summary>The texts are in the order of the real page, with the runes above the other stats.</summary>
    [Fact]
    public void Gear_IsReadFromWhatThePageShows()
    {
        var items = JsonSerializer.Serialize(new object[]
        {
            Item(1, 135, "Doom Bite\nShortsword\nOne Hand Swords\nPhysical Damage: 10-20\nAttacks per Second: 1.55\nRequires: Level 22, 37 Dex\nAdds 5 to 9 Physical Damage\nFind on PoE2 Trade"),
            Item(1, 455, "Withered Wand\nWands\n50% increased Spell Damage"),
            Item(1, 295, "Temporalis\nSilk Robe\nBody Armours\nEnergy Shield:\n64\nRequires: Level 22, 37 Int\n+15 to Intelligence\n+(100-150) to maximum Energy Shield\n(5-30)% of Damage taken Recouped as Life\nThe final element."),
            Item(1, 375, "Rune Loop\nGold Ring\nRings\n+30 to maximum Life"),
            Item(1, 215, "Pain Grip\nIron Ring\nRings\n+12% to Fire Resistance"),
            Item(1, 100, "Seething Lesser Life Flask of the Fox\nLife Flasks\nRecovers 80 Life over 3 Seconds"),
            Item(1, 90, "Set 1\nSet 2\nJewels"),
            Item(2, 135, "Withered Wand\nWands\n20% increased Spell Damage"),
            Item(2, 295, "Other Robe\nSilk Robe\nBody Armours\n+1 to maximum Life"),
        });
        var page = Page("{}")[..^1] + $", \"items\": {items} }}";

        var gear = Fakes.CreateImporter().ImportCharacterPage(Url, page).Character!.Equipment;

        Assert.Equal(
            [GearSlot.Weapon1, GearSlot.Offhand1, GearSlot.Weapon2, GearSlot.BodyArmour, GearSlot.Ring1, GearSlot.Ring2, GearSlot.LifeFlask],
            gear.Keys.Order());
        Assert.Contains("50% increased Spell Damage", gear[GearSlot.Offhand1]);
        Assert.Contains("20% increased Spell Damage", gear[GearSlot.Weapon2]);
        Assert.Contains("Pain Grip", gear[GearSlot.Ring1]);

        var robe = new ItemTextParser(Fakes.GameData).Parse(gear[GearSlot.BodyArmour])!;
        Assert.True(robe.IsUnique);
        Assert.Equal("Temporalis", robe.Name);
        Assert.Equal("Silk Robe", robe.BaseType);
        Assert.Equal(22, robe.RequiredLevel);
        Assert.Equal(64, robe.Numbers.EnergyShield);
        Assert.Contains("+125 to maximum Energy Shield", robe.Stats);
        Assert.Contains("18% of Damage taken Recouped as Life", robe.Stats);
        Assert.InRange(new ItemTextParser(Fakes.GameData).Parse(gear[GearSlot.Weapon1])!.Numbers.DamagePerSecond, 23.1, 23.4);

        static object Item(int set, int x, string text) => new { set, x, y = 100, texts = new[] { "Advertisement\nRemove Ads\nx", text } };
    }

    [Fact]
    public void Passives_CanBeInThePartsOfThePage()
    {
        var page = Page("{}")[..^1] + """, "props": [ { "data": { "isLoading": false } }, { "passiveTree": { "mainTree": { "selectedSlugs": [ "node-59779" ] }, "set1Tree": { "selectedSlugs": [ "node-4" ] } } } ] }""";

        var passives = Fakes.CreateImporter().ImportCharacterPage(Url, page).Character!.Passives;

        Assert.Equal(2, passives.Count);
        Assert.Equal(1, passives[4]);
    }

    /// <summary>The names are made up, since nobody knows those of the site.</summary>
    [Fact]
    public void Passives_AreFoundWithoutKnowingTheirName()
    {
        var game = Fakes.GameData;
        var start = game.FindClass("Ranger")!.StartNodeId;
        var main = Walk(start, 30, []);
        var first = Walk(main[^1], 5, main);
        var second = Walk(main[^1], 4, [.. main, .. first]);
        var keystones = game.Passives.Values.Where(x => x.Kind == PassiveKind.Keystone).Select(x => x.Id).ToList();
        var lists = JsonSerializer.Serialize(new object[]
        {
            new { path = "props.tree.keystones", ids = keystones },
            new { path = "props.tree.hoveredPath", ids = main.Take(20) },
            new { path = "props.tree.notables", ids = main.Take(4) },
            new { path = "props.allocated", ids = main.Concat(first).Concat(second).Select(x => $"node-{x}") },
            new { path = "state.weaponSet1", ids = first },
            new { path = "state.byWeapon.set_two", ids = second },
            new { path = "props.sizes", ids = new[] { 1, 2, 3 } },
        });

        var passives = Fakes.CreateImporter().ImportCharacterPage(Url, Page("{}")[..^1] + $", \"lists\": {lists} }}").Character!.Passives;

        Assert.Equal(39, passives.Count);
        Assert.All(main, x => Assert.Equal(0, passives[x]));
        Assert.All(first, x => Assert.Equal(1, passives[x]));
        Assert.All(second, x => Assert.Equal(2, passives[x]));

        // Passives that hang together, like those of a character.
        List<int> Walk(int from, int count, IReadOnlyList<int> known)
        {
            var result = new List<int>();
            var open = new Queue<int>(known.Append(from).Reverse());
            while (result.Count < count && open.TryDequeue(out var id))
            {
                foreach (var next in game.FindPassive(id)!.Connections.Where(x => !known.Contains(x) && !result.Contains(x) && game.FindPassive(x) is { IsAscendancy: false, CostsPoint: true, OnlyForAscendancy: null }))
                {
                    if (result.Count == count) break;

                    result.Add(next);
                    open.Enqueue(next);
                }
            }

            return result;
        }
    }

    /// <summary>All gems of a real page, by the names in its pictures.</summary>
    [Theory]
    [InlineData("Projected Mirage", "gas-arrow concentrated-area cooldown-recovery-ii elemental-armament-ii heavy-projectiles-ii")]
    [InlineData("Remnants of Kalguur", "khatals-rejuvenation abundant-remnants-ii harmonic-remnants-ii")]
    [InlineData("Blazing Vortex", "rapid-attacks-ii durability-ii")]
    [InlineData("Blink", "rapid-casting-ii uhtreds-augury")]
    [InlineData("Ghost Dance", "atziris-communion direstrike-ii clarity-ii cool-headed her-declaration")]
    [InlineData("Herald of Ice", "magnified-area-ii execute-iii longshot-ii living-lightning-ii")]
    [InlineData("Herald of Thunder", "elemental-focus")]
    [InlineData("Wind Dancer", "knockback")]
    [InlineData("Elemental Weakness", "efficiency-ii prolonged-duration-ii heightened-curse cursed-ground kalisas-crescendo")]
    [InlineData("Frost Bomb", "potent-exposure")]
    [InlineData("Gas Arrow", "diallas-desire voranas-siege")]
    public void Gems_AreFoundByTheirPictures(string skill, string pictures)
    {
        var supports = pictures.Split(' ');
        var shown = JsonSerializer.Serialize(new { header = new[] { "x", "Infiltrator", "Level 98" }, gems = new[] { new { name = skill, supports } } });

        var character = Fakes.CreateImporter().ImportCharacterPage(Url, Page("{}", shown)).Character!;

        Assert.Equal("Infiltrator", character.Ascendancy);
        Assert.Equal(supports.Length + 1, character.Gems.Count);
        Assert.All(character.Gems, x => Assert.NotNull(x.GemId));
        Assert.All(character.Gems.Skip(1), x => Assert.Equal(skill, x.SkillName));
    }

    [Fact]
    public void OtherBuildsOnThePage_AreNotTheCharacter()
    {
        const string other = """
            { "similar": [ { "name": "Best Build", "skillGems": { "gems": [ { "activeSkill": { "gemSlug": "archmageplayer" }, "subSkills": [] } ] },
              "passiveTree": { "mainTree": { "selectedSlugs": [ "node-59779" ] } }, "equipment": { "helmet": { "commonItem": { "name": "Rusted Greathelm" } } } } ] }
            """;

        var character = Fakes.CreateImporter().ImportCharacterPage(Url, Page(other)).Character!;

        Assert.Empty(character.Equipment);
        Assert.Empty(character.Passives);
        Assert.DoesNotContain(character.Gems, x => x.Name == "Archmage");
    }

    [Fact]
    public void PageOfAnotherCharacter_NeedsReload()
    {
        var result = Fakes.CreateImporter().ImportCharacterPage(Url, Page(Planner, loaded: "https://mobalytics.gg/poe-2/top-characters"));

        Assert.Equal(ImportStatus.NeedsReload, result.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a page")]
    [InlineData("{}")]
    [InlineData("{ broken")]
    [InlineData("""{ "sidekick": 1, "error": "x" }""")]
    public void EmptyPages_AreNoError(string content)
    {
        var result = Fakes.CreateImporter().ImportCharacterPage(Url, content);

        Assert.False(result.IsSuccess);
        Assert.NotEmpty(result.Message);
    }

    [Theory]
    [InlineData(Url, true)]
    [InlineData("https://www.mobalytics.gg/de/poe-2/profile/tester/characters/TestShadow/?utm=1", true)]
    [InlineData("https://mobalytics.gg/poe-2/profile/tester/builds/x", false)]
    [InlineData("https://mobalytics.gg/poe-2/top-characters", false)]
    [InlineData("https://example.com/poe-2/profile/tester/characters/TestShadow", false)]
    [InlineData(null, false)]
    public void Links_AreRecognised(string? url, bool isCharacter)
    {
        var importer = Fakes.CreateImporter();

        Assert.Equal(isCharacter, importer.IsCharacterUrl(url));
        Assert.Equal(isCharacter, importer.Detect(url) == PastedTextKind.MobalyticsCharacterUrl);
    }

    [Fact]
    public async Task Link_AsksForTheBrowser_WhenTheSiteWantsOne()
    {
        var result = await Fakes.CreateImporter().ImportCharacterAsync(Url + "?utm=1");

        Assert.Equal(ImportStatus.NeedsBrowser, result.Status);
        Assert.Equal(Url, result.Url);
    }

    [Fact]
    public async Task Link_IsReadWithoutABrowser_WhenThePageHasEverything()
    {
        var html = $"<html><script>window.__PRELOADED_STATE__ = {Game};</script></html>";
        var result = await Fakes.CreateImporter(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html) }).ImportCharacterAsync(Url);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(42, result.Character!.Level);
        Assert.Equal(3, result.Character.Equipment.Count);
    }

    [Fact]
    public void ScriptText_CanComeInQuotes()
    {
        var result = Fakes.CreateImporter().ImportCharacterPage(Url, JsonSerializer.Serialize(Page(Planner)));

        Assert.True(result.IsSuccess, result.Message);
    }
}
