using System.IO.Compression;
using System.Net;
using System.Text;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Import;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

public sealed class ImportTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("sidekick-builds-").FullName;

    public void Dispose() => Directory.Delete(folder, true);

    private static string BuildFile(string name, string passives = "", string skills = "", string gear = "") => $$"""
        {
          "name": "{{name}}",
          "author": "Tester",
          "ascendancy": "Duelist1",
          "description": "Made for a test, <b>see</b> https://example.com/guide",
          "passives": [{{passives}}],
          "skills": [{{skills}}],
          "inventory_slots": [{{gear}}]
        }
        """;

    private static string ToCode(string xml)
    {
        using var result = new MemoryStream();
        using (var stream = new ZLibStream(result, CompressionLevel.Optimal)) stream.Write(Encoding.UTF8.GetBytes(xml));
        return Convert.ToBase64String(result.ToArray()).Replace('+', '-').Replace('/', '_');
    }

    private static string PobXml()
    {
        var nodes = Sample.Nearest;

        // The program writes the passives in no useful order.
        var attribute = nodes.Select(x => Sample.GameData.FindPassive(x)!).First(x => x.Stats.Any(stat => stat.EndsWith("any Attribute"))).Id;
        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <PathOfBuilding2>
              <Build level="37" className="Duelist" ascendClassName="Knight" targetVersion="0_1">
                <PlayerStat stat="Str" value="84"/><PlayerStat stat="Dex" value="41"/><PlayerStat stat="Int" value="17"/><PlayerStat stat="Spirit" value="60"/>
              </Build>
              <Tree activeSpec="2">
                <Spec title="Leveling" nodes="{Sample.GetStart("Duelist")},{string.Join(',', nodes.Take(10))}"/>
                <Spec title="Endgame" nodes="{Sample.GetStart("Duelist")},{string.Join(',', nodes.Take(22).Reverse())}">
                  <WeaponSet1 nodes="{nodes[20]}"/>
                  <WeaponSet2 nodes="{nodes[21]}"/>
                  <Overrides><AttributeOverride strNodes="{attribute}" dexNodes="" intNodes=""/></Overrides>
                </Spec>
              </Tree>
              <Skills activeSkillSet="2">
                <SkillSet id="1" title="Leveling">
                  <Skill enabled="true"><Gem nameSpec="Earthquake" skillId="EarthquakePlayer" level="5" quality="0" enabled="true"/></Skill>
                </SkillSet>
                <SkillSet id="2" title="Endgame">
                  <Skill enabled="true" set1="true" set2="false">
                    <Gem nameSpec="Sunder" level="11" quality="10" enabled="true"/>
                    <Gem nameSpec="Heavy Swing" level="1" quality="0" enabled="true"/>
                    <Gem nameSpec="Heft" level="1" quality="0" enabled="false"/>
                  </Skill>
                  <Skill enabled="true" set1="true" set2="true"><Gem nameSpec="War Banner" level="8" quality="0" enabled="true"/></Skill>
                </SkillSet>
              </Skills>
              <Items activeItemSet="1">
                <Item id="1">
            Rarity: RARE
            Storm Spiral
            Ruby Ring
            --------
            Item Level: 40
            LevelReq: 24
            Implicits: 1
            +25% to Fire Resistance
            +33 to maximum Life
            +12 to Strength
                </Item>
                <Item id="2">
            Rarity: NORMAL
            Rattling Sceptre
            Item Level: 20
            Implicits: 0
                </Item>
                <ItemSet id="1" title="Default"><Slot name="Ring 1" itemId="1"/><Slot name="Weapon 1 Swap" itemId="2"/><Slot name="Ring 2" itemId="0"/></ItemSet>
              </Items>
              <Notes>^7Hit things ^xFF0000hard.</Notes>
            </PathOfBuilding2>
            """;
    }

    [Theory]
    [InlineData("https://mobalytics.gg/poe-2/builds/some-build", PastedTextKind.MobalyticsGuideUrl)]
    [InlineData("mobalytics.gg/poe-2/builds/some-build?ws=1", PastedTextKind.MobalyticsGuideUrl)]
    [InlineData("Look at this https://mobalytics.gg/poe-2/builds/some-build!", PastedTextKind.MobalyticsGuideUrl)]
    [InlineData("https://mobalytics.gg/poe-2/builds", PastedTextKind.MobalyticsOtherUrl)]
    [InlineData("https://mobalytics.gg/poe/builds/some-build", PastedTextKind.PathOfExile1)]
    [InlineData("https://pobb.in/AbC_d-1", PastedTextKind.PathOfBuildingUrl)]
    [InlineData("https://poe.ninja/poe2/pob/12ab", PastedTextKind.NinjaUrl)]
    [InlineData("poe.ninja/poe2/profile/Someone-1234/standard/character/Somebody", PastedTextKind.NinjaUrl)]
    [InlineData("https://poe2db.tw/us/pob/abc", PastedTextKind.PathOfBuildingUrl)]
    [InlineData("https://example.com/build", PastedTextKind.UnsupportedUrl)]
    [InlineData("just some words", PastedTextKind.Unknown)]
    [InlineData("  ", PastedTextKind.Empty)]
    [InlineData(null, PastedTextKind.Empty)]
    public void PastedLinksAreRecognised(string? text, PastedTextKind kind) => Assert.Equal(kind, Fakes.CreateImporter().Detect(text));

    [Fact]
    public void OtherPastedTextsAreRecognised()
    {
        var importer = Fakes.CreateImporter();
        var file = Path.Combine(folder, "my build.build");
        File.WriteAllText(file, BuildFile("Test"));

        Assert.Equal(PastedTextKind.BuildFile, importer.Detect(BuildFile("Test")));
        Assert.Equal(PastedTextKind.PathOfBuildingCode, importer.Detect(ToCode(PobXml())));
        Assert.Equal(PastedTextKind.PathOfBuildingCode, importer.Detect(PobXml()));
        Assert.Equal(PastedTextKind.PathOfExile1, importer.Detect(ToCode(PobXml().Replace("PathOfBuilding2", "PathOfBuilding"))));
        Assert.Equal(PastedTextKind.Item, importer.Detect("Item Class: Rings\nRarity: Rare\nStorm Spiral\nRuby Ring\n--------\nItem Level: 40"));
        Assert.Equal(PastedTextKind.FilePath, importer.Detect($"\"{file}\""));
        Assert.Equal(PastedTextKind.FilePath, importer.Detect(new Uri(file).AbsoluteUri));
    }

    [Fact]
    public async Task ABuildFileBecomesAGuide()
    {
        var first = Sample.GameData.FindPassive(Sample.Nearest[0])!;
        var second = Sample.GameData.FindPassive(Sample.Nearest[1])!;
        var sunder = Sample.GameData.FindGem("Sunder")!.Id;
        var support = Sample.GameData.FindGem("Heavy Swing")!.Id;
        var text = BuildFile(
            "Giga Test",
            $$"""{"id": "{{first.StringId}}"}, {"id": "{{second.StringId}}", "weapon_set": 2, "level_interval": [12, 100], "additional_text": "Take this early"}, {"id": "not-in-the-game"}""",
            $$"""{"id": "{{sunder}}", "level_interval": [35, 60], "support_skills": [{"id": "{{support}}"}, "Metadata/Items/Gems/SupportGemNotReal"]}""",
            """{"inventory_id": "Weapon2", "additional_text": "Rattling Sceptre\n1. 80% increased Spirit\n2. +2 to Level of all Minion Skills"}, {"inventory_id": "Flask1", "slot_x": 1, "additional_text": "Any"}""");

        var result = await Fakes.CreateImporter().ImportAsync(text);

        Assert.True(result.IsSuccess);
        var guide = result.Guide!;
        Assert.Equal(("Giga Test", "Tester", GuideSource.BuildFile, "Duelist"), (guide.Name, guide.Author!, guide.Source, guide.ClassName!));
        Assert.Equal("https://example.com/guide", guide.Url);
        var stage = Assert.Single(guide.Stages);
        Assert.Equal([first.Id, second.Id], stage.Passives.Select(x => x.NodeId));
        Assert.Equal([0, 2], stage.Passives.Select(x => x.WeaponSet));
        Assert.Equal((12, "Take this early"), (stage.Passives[1].FromLevel!.Value, stage.Passives[1].Note!));
        var skill = Assert.Single(stage.Skills);
        Assert.Equal(("Sunder", 35, 60), (skill.Name, skill.FromLevel!.Value, skill.ToLevel!.Value));
        Assert.Equal(["Heavy Swing", "Not Real"], skill.Supports.Select(x => x.Name));
        Assert.Equal("Rattling Sceptre", stage.GetGear(GearSlot.Weapon2).Single().BaseType);
        Assert.Equal(2, stage.GetGear(GearSlot.Weapon2).Single().Stats.Count);
        Assert.Single(stage.GetGear(GearSlot.ManaFlask));
        Assert.Equal(2, guide.Warnings.Count);
    }

    [Fact]
    public async Task FilesAndZipsBecomeStages()
    {
        var zip = Path.Combine(folder, "guide.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            foreach (var (name, title) in new[] { ("10 - Endgame.build", "Giga Test - Endgame"), ("2 - Act 2.build", "Giga Test - Act 2"), ("1 - Act 1.build", "Giga Test - Act 1") })
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                writer.Write(BuildFile(title, $"\"{Sample.GameData.FindPassive(Sample.Nearest[0])!.StringId}\""));
            }

            using var other = new StreamWriter(archive.CreateEntry("readme.txt").Open());
            other.Write("Hello");
        }

        var result = await Fakes.CreateImporter().ImportFilesAsync([zip]);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal("Giga Test", result.Guide!.Name);
        Assert.Equal(["Act 1", "Act 2", "Endgame"], result.Guide.Stages.Select(x => x.Name));
        Assert.Equal((1, 1), (result.Guide.Stages[0].MinLevel, result.Guide.Stages[0].MinAct!.Value));
        Assert.Equal(100, result.Guide.Stages[2].MaxLevel);
    }

    [Fact]
    public async Task AFileThatIsNoGuideIsRefused()
    {
        var file = Path.Combine(folder, "other.build");
        await File.WriteAllTextAsync(file, "{\"hello\": 1}");
        var importer = Fakes.CreateImporter();

        Assert.False((await importer.ImportFilesAsync([file])).IsSuccess);
        var missing = await importer.ImportFilesAsync([Path.Combine(folder, "gone.build")]);
        Assert.False(missing.IsSuccess);
        Assert.NotEmpty(missing.Message);
    }

    [Fact]
    public async Task APathOfBuildingCodeBecomesAGuide()
    {
        var result = await Fakes.CreateImporter().ImportAsync(ToCode(PobXml()));

        Assert.True(result.IsSuccess, result.Message);
        var guide = result.Guide!;
        Assert.Equal(("Duelist", "Knight", GuideSource.PathOfBuilding), (guide.ClassName!, guide.Ascendancy!, guide.Source));
        Assert.Equal(["Leveling", "Endgame"], guide.Stages.Select(x => x.Name));
        Assert.Equal(["Earthquake"], guide.Stages[0].Skills.Select(x => x.Name));

        var stage = guide.Stages[1];
        Assert.Equal(["Sunder", "War Banner"], stage.Skills.Select(x => x.Name));
        Assert.Equal((WeaponSets.Set1, WeaponSets.None), (stage.Skills[0].WeaponSets, stage.Skills[1].WeaponSets));
        Assert.Equal(["Heavy Swing"], stage.Skills[0].Supports.Select(x => x.Name));
        Assert.Equal([1, 2], stage.Passives.Select(x => x.WeaponSet).Where(x => x > 0).Order());
        Assert.Equal(GameAttribute.Strength, stage.Passives.Single(x => x.Attribute != null).Attribute);
        Assert.True(stage.PassiveOrderIsGuessed);
        Assert.True(Sample.IsConnected(stage.Passives.Where(x => x.WeaponSet == 0).Select(x => x.NodeId), [Sample.GetStart("Duelist")]));
        Assert.Equal("Ruby Ring", stage.GetGear(GearSlot.Ring1).Single().BaseType);
        Assert.Equal("Rattling Sceptre", stage.GetGear(GearSlot.Weapon2).Single().BaseType);
        Assert.Contains("Hit things hard.", guide.Notes[0].Text);
    }

    [Fact]
    public async Task ACodeSaysWhatWasPickedForQuests()
    {
        const string Config = """
            <Config activeConfigSet="1"><ConfigSet id="1">
              <Input name="questAct 2Valley of the TitansMedallion" string="30% increased Charm Effect Duration&#10;+1 Charm Slot"/>
              <Input name="questAct 4Halls Of The DeadTasalio's Test" string="+5% to Cold Resistance"/>
              <Input name="questAct 4Abandoned PrisonGoddess of Justice" string="30% increased Life Recovery from Flasks"/>
              <Input name="multiplierRage" number="30"/>
            </ConfigSet></Config></PathOfBuilding2>
            """;
        var result = await Fakes.CreateImporter().ImportCharacterAsync(ToCode(PobXml().Replace("</PathOfBuilding2>", Config)));

        Assert.Equal(["a2-valley-of-the-titans", "a4-abandoned-prison", "a4-test-of-tasalio"], result.Character!.Rewards.Keys.Order());
        Assert.Equal((1, 0, 1), (result.Character.Rewards["a2-valley-of-the-titans"]!.Value, result.Character.Rewards["a4-abandoned-prison"]!.Value, result.Character.Rewards["a4-test-of-tasalio"]!.Value));
    }

    [Fact]
    public async Task APathOfBuildingCodeIsACharacterToo()
    {
        var result = await Fakes.CreateImporter().ImportCharacterAsync(ToCode(PobXml()));

        Assert.True(result.IsSuccess, result.Message);
        var character = result.Character!;
        Assert.Equal((37, "Duelist", "Knight", 60), (character.Level, character.ClassName!, character.Ascendancy!, character.Spirit!.Value));
        Assert.Equal(new AttributeValues(84, 41, 17), character.Attributes);
        Assert.Equal(22, character.Passives.Count);
        Assert.Equal((1, 2), (character.Passives[Sample.Nearest[20]], character.Passives[Sample.Nearest[21]]));
        Assert.Equal(["Sunder", "Heavy Swing", "War Banner"], character.Gems.Select(x => x.Name));
        Assert.Equal((11, "Sunder"), (character.Gems[0].Level, character.Gems[1].SkillName!));

        // The items have to be readable like those copied in the game.
        var advisor = new ItemAdvisor(Fakes.GameData);
        var ring = advisor.Parse(character.Equipment[GearSlot.Ring1])!;
        Assert.Equal(("Ruby Ring", 12), (ring.BaseType!, ring.Numbers.Attributes.Strength));
        Assert.Contains("+33 to maximum Life", ring.Stats);
        Assert.Equal("Sceptres", advisor.Parse(character.Equipment[GearSlot.Weapon2])!.ItemClass);
    }

    [Fact]
    public async Task ALinkToACodeIsLoaded()
    {
        string? asked = null;
        var importer = Fakes.CreateImporter(url =>
        {
            asked = url;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(ToCode(PobXml())),
            };
        });

        var result = await importer.ImportAsync("https://pobb.in/AbCdEf");

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal("https://pobb.in/pob/AbCdEf", asked);
        Assert.Equal("https://pobb.in/AbCdEf", result.Guide!.Url);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, ImportStatus.NotFound)]
    [InlineData(HttpStatusCode.Forbidden, ImportStatus.NeedsBrowser)]
    public async Task RefusalsAreSimpleResults(HttpStatusCode code, ImportStatus status)
    {
        var result = await Fakes.CreateImporter(_ => new HttpResponseMessage(code)).ImportAsync("https://mobalytics.gg/poe-2/builds/some-build");

        Assert.Equal(status, result.Status);
        Assert.Null(result.Guide);
        Assert.NotEmpty(result.Message);
        if (status == ImportStatus.NeedsBrowser) Assert.StartsWith("https://mobalytics.gg/poe-2/builds/some-build", result.Url);
    }

    [Fact]
    public async Task NoInternetIsASimpleResult()
    {
        var result = await Fakes.CreateImporter(_ => throw new HttpRequestException("No route to host")).ImportAsync("https://pobb.in/AbCdEf");

        Assert.Equal(ImportStatus.Offline, result.Status);
        Assert.DoesNotContain("route", result.Message);
    }

    [Theory]
    [InlineData("just some words")]
    [InlineData("https://example.com/build")]
    [InlineData("https://mobalytics.gg/poe/builds/some-build")]
    public async Task OtherTextsAreRefusedKindly(string text)
    {
        var result = await Fakes.CreateImporter().ImportAsync(text);

        Assert.Equal(ImportStatus.NotSupported, result.Status);
        Assert.NotEmpty(result.Message);
    }
}
