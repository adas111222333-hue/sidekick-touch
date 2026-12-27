using System.Net;
using System.Text.Json;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Import;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

/// <summary>
/// The shape of the data follows real pages, the guide in it is made up.
/// </summary>
public class MobalyticsTests
{
    private const string Url = "https://mobalytics.gg/poe-2/builds/test-duelist";

    private const string Document = """
        {
          "id": "b1330f58-0000-0000-0000-b9e48285681b",
          "type": "builds",
          "slugifiedName": "test-duelist",
          "author": { "name": "Tester" },
          "tags": { "data": [
            { "groupSlug": "class", "name": "Duelist" },
            { "groupSlug": "ascendancy", "name": "Master at Arms" },
            { "groupSlug": "patch", "name": "1.0" } ] },
          "content": [
            { "id": "w-var", "__typename": "NgfDocumentCmWidgetContentVariantsV1", "data": { "childrenVariants": [
              { "id": "v-end", "title": "Endgame", "childrenIds": [] },
              { "id": "v-1", "title": "Level 1 - 40", "childrenIds": [ "w-gems", "w-gear" ],
                "description": { "value": { "root": { "children": [ { "type": "paragraph", "children": [ { "type": "text", "text": "Start with a sword." } ] } ] } } } } ] } },
            { "id": "w-gems", "__typename": "Poe2DocumentUgWidgetSkillGemsV1", "data": {
              "description": { "root": { "children": [ { "type": "paragraph", "children": [
                { "type": "text", "text": "Use " }, { "type": "static-data-widget", "label": "Parry" }, { "type": "text", "text": " first." } ] } ] } } } },
            { "id": "w-gear", "__typename": "Poe2DocumentUgWidgetEquipmentV1", "data": {
              "description": { "root": { "children": [
                { "type": "listitem", "children": [ { "type": "text", "text": "Boots: Movement Speed > Resists > Life" } ] },
                { "type": "listitem", "children": [ { "type": "text", "text": "Helmet: Life > Resists" } ] } ] } } } },
            { "id": "w-text", "__typename": "NgfDocumentCmWidgetRichTextSimplifiedV2", "data": { "title": "Overview", "content": "<p>Fast &amp; simple</p>" } } ],
          "data": {
            "name": "Test Duelist",
            "pobCode": null,
            "questRewards": { "quests": [
              { "quest": { "slug": "q1", "name": "Ancient Vows", "act": "Act 2", "area": "Valley of the Titans" },
                "reward": { "slug": "r1", "name": "Sun Clan", "bakedDescription": "30% increased Charm Effect Duration\n+1 Charm Slot", "modifiers": [] } },
              { "quest": { "slug": "q2", "name": "Test of Tasalio", "act": "Act 4", "area": "Halls of the Dead" },
                "reward": { "slug": "r2", "name": "Cold Tattoo", "bakedDescription": "+5% to Cold Resistance", "modifiers": [] } } ] },
            "buildVariants": { "values": [
              { "id": "v-end",
                "skillGems": { "gems": [ { "activeSkill": { "gemSlug": "archmageplayer", "name": "Archmage", "level": 20 }, "subSkills": [] } ] },
                "passiveTree": { "mainTree": { "selectedSlugs": [ "node-59779", "node-999999" ] } } },
              { "id": "v-1",
                "skillGems": {
                  "gems": [
                    { "weaponSet": "SET_2", "activeSkill": { "gemSlug": "contagionplayer", "name": "Contagion", "level": 9 },
                      "subSkills": [ { "gemSlug": "supportunleashplayer" }, { "gemSlug": "supportrapidattacksplayer" }, { "gemSlug": "supportbrandnewthingplayertwo" } ] },
                    { "activeSkill": { "gemSlug": "heraldoficeplayer", "name": "Herald of Ice" }, "subSkills": null } ],
                  "priorityGems": [
                    { "gemSlug": "supportrapidattacksplayer", "name": "Rapid Attacks I", "parentActiveSkillGemSlug": "contagionplayer" },
                    { "gemSlug": "supportunleashplayer", "name": "Unleash", "parentActiveSkillGemSlug": "contagionplayer" } ] },
                "passiveTree": {
                  "mainTree": { "selectedSlugs": [ "node-44605", "node-13081", "node-59779", "node-97", "node-14254" ], "priorityList": [ { "slug": "node-44605", "name": "Remorseless" } ] },
                  "set1Tree": { "selectedSlugs": [ "node-52442" ] },
                  "set2Tree": null,
                  "ascendancyTree": { "selectedSlugs": [ "node-62386", "node-45394", "node-30726" ] },
                  "attributeNodes": [],
                  "jewels": [ { "isUnique": false, "jewelSlug": "jewel-jewelstr", "nodeSlug": "node-31683", "prefixSlugs": [ "JewelArmour" ], "suffixSlugs": [ "" ] } ] },
                "equipment": {
                  "priorityList": [ { "name": "Withered Wand", "type": "mainHand", "slug": "wand", "notes": "Get this first" } ],
                  "mainHand": {
                    "set1": { "commonItem": { "slug": "wand", "isUnique": false, "name": "Withered Wand", "explicitDescriptions": [
                        { "description": "50% increased Spell Damage", "mustHave": true }, { "description": "+(80-99) to maximum Mana" } ] },
                      "runes": [ { "slug": "soulcore-runeaccuracylesser" } ] },
                    "set2": { "commonItem": { "slug": "u", "isUnique": true, "name": "Agnar", "explicitDescriptions": [ { "description": "Something" } ] } } },
                  "amulet": { "commonItem": { "name": "Amber Amulet", "isUnique": false, "explicitDescriptions": [] }, "anointment": { "slug": "anointment-ire_ire_remorseless" } },
                  "boots": { "commonItem": { "name": "Mail Sabatons", "isUnique": false, "explicitDescriptions": [] } } } } ] } }
        }
        """;

    private static string Html => """
        <html><head><title>Test</title></head><body><h1>PoE 2 Test Duelist</h1>
        <button data-key="v-1" role="tab"><div>Level 1 - 40</div></button>
        <script>window.__PRELOADED_STATE__={"poe2State":{"apollo":{"graphqlV2":{"queries":[
          {"state":{"data":[{"game":{"documents":{"featured":[{"data":{"name":"Other","buildVariants":{"values":[{"id":"x"}]}}}]}}}]}},
          {"state":{"data":[{"game":{"documents":{"userGeneratedDocumentBySlug":{"data":DOCUMENT}}}}]}}]}}}};</script></body></html>
        """.Replace("DOCUMENT", Document);

    private static BuildGuide Import()
    {
        var result = Fakes.CreateImporter().ImportPage(Url + "?tab=activeVariantId%2Cv-1", Html);
        Assert.True(result.IsSuccess, result.Message);
        return result.Guide!;
    }

    [Fact]
    public void TheGuideItselfIsRead()
    {
        var guide = Import();

        Assert.Equal("Test Duelist", guide.Name);
        Assert.Equal("Tester", guide.Author);
        Assert.Equal(Url, guide.Url);
        Assert.Equal("Duelist", guide.ClassName);
        Assert.Equal("Master at Arms", guide.Ascendancy);
        Assert.Equal("1.0", guide.GameVersion);
        Assert.Equal("Fast & simple", Assert.Single(guide.Notes).Text);
        Assert.Contains(guide.Warnings, x => x.Contains("1 passives are not in the current tree"));
    }

    [Fact]
    public void StagesAreSortedAndHaveLevels()
    {
        var stages = Import().Stages;

        Assert.Equal(["Level 1 - 40", "Endgame"], stages.Select(x => x.Name));
        Assert.Equal((1, 74), (stages[0].MinLevel, stages[0].MaxLevel));
        Assert.Equal((75, 100), (stages[1].MinLevel, stages[1].MaxLevel));
        Assert.False(stages[0].LevelsAreGuessed);
        Assert.True(stages[1].LevelsAreGuessed);
        Assert.Contains(stages[0].Notes, x => x.Text == "Start with a sword.");
        Assert.Contains(stages[0].Notes, x => x.Text == "Use Parry first.");
    }

    [Fact]
    public void SkillsHaveSupportsInTheAuthorsOrder()
    {
        var skills = Import().Stages[0].Skills;

        Assert.Equal(["Contagion", "Herald of Ice"], skills.Select(x => x.Name));
        Assert.Equal(WeaponSets.Set2, skills[0].WeaponSets);
        Assert.Equal(9, skills[0].GemLevel);
        Assert.Equal(["Rapid Attacks I", "Unleash", "Brandnewthing II"], skills[0].Supports.Select(x => x.Name));
        Assert.Null(skills[0].Supports[2].GemId);
        Assert.Equal(1, skills[0].FromLevel);
        Assert.Equal(GemKind.Spirit, skills[1].Kind);
        Assert.Equal(10, skills[1].FromLevel);
    }

    [Fact]
    public void PassivesCanBeTakenInOrder()
    {
        var stage = Import().Stages[0];

        Assert.Equal([59779, 97, 14254, 13081, 44605, 52442], stage.Passives.Select(x => x.NodeId));
        Assert.Equal(1, stage.Passives[^1].WeaponSet);
        Assert.True(stage.PassiveOrderIsGuessed);
        Assert.Equal([45394, 30726], stage.AscendancyPassives.Select(x => x.NodeId));
        var jewel = Assert.Single(stage.Jewels);
        Assert.Equal(("Ruby", 31683), (jewel.BaseType, jewel.NodeId));
        Assert.Contains("increased Armour", Assert.Single(jewel.Stats).Text);
    }

    [Fact]
    public void GearIsReadForBothWeaponSets()
    {
        var stage = Import().Stages[0];

        var wand = Assert.Single(stage.GetGear(GearSlot.Weapon1));
        Assert.Equal(("Withered Wand", "Wands", "Get this first"), (wand.BaseType, wand.ItemClass, wand.Note));
        Assert.Equal(["50% increased Spell Damage", "+(80-99) to maximum Mana"], wand.Stats.Select(x => x.Text));
        Assert.True(wand.Stats[0].IsRequired);
        Assert.Equal(50, wand.Stats[0].Value);
        Assert.Equal(["Lesser Vision Rune"], wand.Runes);

        var sword = Assert.Single(stage.GetGear(GearSlot.Weapon2));
        Assert.Equal("Agnar", sword.UniqueName);
        Assert.Empty(sword.Stats);
        Assert.Equal("Remorseless", Assert.Single(stage.GetGear(GearSlot.Amulet)).Anointment);
        Assert.Equal([GearSlot.Weapon1], stage.GearPriority);
    }

    [Fact]
    public void StatsAreTakenFromTheText()
    {
        var stage = Import().Stages[0];

        Assert.Equal(["Movement Speed", "Resists", "Life"], Assert.Single(stage.GetGear(GearSlot.Boots)).Stats.Select(x => x.Text));
        Assert.Equal(["Life", "Resists"], Assert.Single(stage.GetGear(GearSlot.Helmet)).Stats.Select(x => x.Text));
    }

    [Fact]
    public void RewardChoicesAreMatched()
    {
        var choices = Import().RewardChoices;

        Assert.Equal(("a2-valley-of-the-titans", 1), (choices[0].RewardId, choices[0].OptionIndex));
        Assert.Equal(("a4-test-of-tasalio", 1), (choices[1].RewardId, choices[1].OptionIndex));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheResultOfThePageScriptIsRead(bool isQuoted)
    {
        var state = "{\"poe2State\":{\"apollo\":{\"graphqlV2\":{\"queries\":[{\"state\":{\"data\":[{\"doc\":{\"data\":" + Document + "}}]}}]}}}}";
        var content = $"{{\"sidekick\":1,\"url\":\"{Url}\",\"loaded\":\"{Url}\",\"title\":\"x\",\"tabs\":{{\"v-1\":\"One\"}},\"state\":{state}}}";
        if (isQuoted) content = JsonSerializer.Serialize(content);

        var result = Fakes.CreateImporter().ImportPage(Url, content);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(2, result.Guide!.Stages.Count);
    }

    [Fact]
    public void WeaponSetsOnThePageAreUsedWhenTheDataHasNone()
    {
        var content = """{"sidekick":1,"url":"URL","loaded":"URL","tabs":{},"cards":[{"name":"Contagion","set":3}],"state":{"doc":{"data":{"name":"x","buildVariants":{"values":[{"id":"a","skillGems":{"gems":[{"activeSkill":{"gemSlug":"contagionplayer"}}]}}]}}}}}""".Replace("URL", Url);

        var guide = Fakes.CreateImporter().ImportPage(Url, content).Guide!;

        Assert.Equal(WeaponSets.Set3, guide.Stages[0].Skills[0].WeaponSets);
    }

    [Theory]
    [InlineData("\"weaponSet\": 2", WeaponSets.Set2)]
    [InlineData("\"set\": \"set1\"", WeaponSets.Set1)]
    [InlineData("\"weaponSets\": [\"SET_1\", \"SET_2\"]", WeaponSets.Both)]
    [InlineData("\"gearSet\": \"III\"", WeaponSets.Set3)]
    [InlineData("\"sets\": { \"set1\": false, \"set2\": true }", WeaponSets.Set2)]
    [InlineData("\"assetUrl\": \"a2\", \"offset\": 1", WeaponSets.None)]
    public void WeaponSetsAreReadInManyForms(string json, WeaponSets sets)
    {
        using var document = JsonDocument.Parse("{" + json + "}");

        Assert.Equal(sets, MobalyticsValues.ReadWeaponSets(document.RootElement));
    }

    [Fact]
    public void AnOldPageHasToBeLoadedAgain()
    {
        var content = """{"sidekick":1,"url":"URL","loaded":"https://mobalytics.gg/poe-2/builds","tabs":{},"state":{"a":1}}""".Replace("URL", Url);

        Assert.Equal(ImportStatus.NeedsReload, Fakes.CreateImporter().ImportPage(Url, content).Status);
    }

    [Fact]
    public void TheOlderFormWithReferencesIsRead()
    {
        var document = """
            { "content": [ { "id": "w", "data": { "childrenVariants": [ { "__ref": "Variant:a" } ] } } ], "author": { "__ref": "Author:1" },
              "data": { "name": "Old", "buildVariants": { "values": [ { "id": "a", "skillGems": { "gems": [ { "activeSkill": { "gemSlug": "contagionplayer" } } ] } } ] } } }
            """;
        var html = "<script>window.__PRELOADED_STATE__={\"gql\":{\"ROOT_QUERY\":{},\"Variant:a\":{\"id\":\"a\",\"title\":\"Act 1\"},\"Author:1\":{\"name\":\"Someone\"},\"Doc:1\":" + document + "}};</script>";

        var guide = Fakes.CreateImporter().ImportPage(Url, html).Guide!;

        Assert.Equal("Someone", guide.Author);
        Assert.Equal("Act 1", Assert.Single(guide.Stages).Name);
        Assert.Contains(guide.Warnings, x => x.Contains("No passive tree"));
    }

    [Fact]
    public async Task ASavedPageKnowsItsAddress()
    {
        var html = Html
            .Replace("<title>", $"<link data-rh=\"true\" rel=\"canonical\" href=\"{Url}\"><title>")
            .Replace("}}}};</script>", "}}}};window.OTHER=[1,{\"a\":2}];</script>");
        var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "Test - Mobalytics.html");
        await File.WriteAllTextAsync(path, html);

        var result = await Fakes.CreateImporter().ImportFilesAsync([path]);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(Import().Id, result.Guide!.Id);
    }

    [Theory]
    [InlineData("<html><body>Nothing</body></html>", ImportStatus.NoGuideOnPage)]
    [InlineData("<script>window.__PRELOADED_STATE__={bad};</script>", ImportStatus.Failed)]
    [InlineData("", ImportStatus.NoGuideOnPage)]
    public void OtherPagesGiveAClearAnswer(string html, ImportStatus status)
    {
        var result = Fakes.CreateImporter().ImportPage(Url, html);

        Assert.Equal(status, result.Status);
        Assert.NotEmpty(result.Message);
    }

    [Fact]
    public async Task ALinkIsLoadedOnce()
    {
        var requests = new List<string>();
        var importer = Fakes.CreateImporter(url =>
        {
            requests.Add(url);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(Html),
            };
        });

        var result = await importer.ImportAsync("https://mobalytics.gg/de/poe-2/builds/test-duelist?x=1");

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal([Url], requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "", ImportStatus.NeedsBrowser)]
    [InlineData(HttpStatusCode.OK, "<title>Just a moment...</title>", ImportStatus.NeedsBrowser)]
    [InlineData(HttpStatusCode.OK, "<html>loaded by scripts</html>", ImportStatus.NeedsBrowser)]
    [InlineData(HttpStatusCode.NotFound, "", ImportStatus.NotFound)]
    [InlineData(HttpStatusCode.BadGateway, "", ImportStatus.Offline)]
    public async Task ARefusedLinkAsksForTheBrowser(HttpStatusCode code, string content, ImportStatus status)
    {
        var importer = Fakes.CreateImporter(_ => new HttpResponseMessage(code)
        {
            Content = new StringContent(content),
        });

        var result = await importer.ImportAsync(Url);

        Assert.Equal(status, result.Status);
        Assert.Equal(Url, result.Url);
    }

    [Fact]
    public void AnImportedGuideGivesAdviceAtEveryLevel()
    {
        var guide = Import();
        foreach (var level in Enumerable.Range(1, 100))
        {
            var advice = Sample.GetAdvice(Sample.Character(level), guide);

            Assert.InRange(level, advice.Stage.MinLevel, advice.Stage.MaxLevel);
            Assert.NotEmpty(advice.NextSteps);
        }
    }
}
