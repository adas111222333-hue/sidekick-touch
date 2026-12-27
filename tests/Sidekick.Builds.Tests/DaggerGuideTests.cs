using System.Text.Json.Nodes;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

/// <summary>
/// The guide the owner of this app follows, from the import to the advice.
/// </summary>
public class DaggerGuideTests
{
    private const string Overkill = "4";

    private static readonly BuildGuide Guide = DaggerGuide.Import();

    private static CharacterState Shadow(int level, string? pinned = null) => Sample.Character(level) with
    {
        ClassName = "Shadow",
        PinnedStageId = pinned,
    };

    [Fact]
    public void AllTabsAreThereInTheAuthorsOrder()
    {
        Assert.Equal(DaggerGuide.Variants.Select(x => x.Name), Guide.Stages.Select(x => x.Name));
        Assert.Equal(DaggerGuide.Variants.Select(x => x.Id), Guide.Stages.Select(x => x.Id));
        Assert.Equal(["1-21", "22-32", "33-40", "41-67", "68-100", "68-100"], Guide.Stages.Select(x => $"{x.MinLevel}-{x.MaxLevel}"));
        Assert.Equal([StageKind.Campaign, StageKind.Campaign, StageKind.Campaign, StageKind.Campaign, StageKind.EarlyEndgame, StageKind.Endgame], Guide.Stages.Select(x => x.Kind));
        Assert.Equal([false, false, false, false, false, true], Guide.Stages.Select(x => x.IsOptional));
        Assert.Equal(("Shadow", "Infiltrator"), (Guide.ClassName, Guide.Ascendancy));
        Assert.Empty(Guide.Warnings);
        Assert.False(Guide.IsOutdated);
    }

    [Fact]
    public void OverkillIsOnlyForPinning()
    {
        foreach (var level in Enumerable.Range(1, 100)) Assert.False(Sample.GetAdvice(Shadow(level), Guide).Stage.IsOptional);

        Assert.Equal("3", Sample.GetAdvice(Shadow(100), Guide).Stage.Id);
        Assert.True(Enumerable.Range(1, 100).All(level => Sample.GetAdvice(Shadow(level), Guide).AllSteps.All(x => x.StageId != Overkill)));
        Assert.Equal("3", Sample.GetAdvice(Shadow(70) with { ReachedEndgame = true, HighestAct = 6 }, Guide).Stage.Id);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(45)]
    [InlineData(66)]
    [InlineData(68)]
    [InlineData(100)]
    public void EveryStageOpensAtEveryLevel(int level)
    {
        foreach (var stage in Guide.Stages)
        {
            var advice = Sample.GetAdvice(Shadow(level, stage.Id), Guide);

            Assert.Equal((stage.Id, StageReason.Pinned), (advice.Stage.Id, advice.StageReason));
            Assert.Equal(stage.Skills.Count, advice.Skills.All.Count);
            Assert.NotEmpty(advice.NextSteps);
            Assert.NotEmpty(advice.Gear.Slots);
            Assert.NotEmpty(advice.Passives.All);
        }
    }

    [Fact]
    public void APinnedStageCanBeUsedBeforeItsLevel()
    {
        // The stage is for level 68 and up. Someone who pins it at 66 wants its gems now, and not an empty page.
        var skills = Sample.GetAdvice(Shadow(66, Overkill), Guide).Skills.All;

        Assert.DoesNotContain(skills, x => x.State == AdviceState.Later);

        // What the gem itself needs still counts.
        Assert.Contains(Sample.GetAdvice(Shadow(20, Overkill), Guide).Skills.All, x => x is { Skill.Name: "Eclipse", State: AdviceState.Later });
    }

    [Fact]
    public async Task APinnedStageStaysPinned()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var library = new Storage.BuildLibrary(new BuildsOptions { DataFolder = folder }, Microsoft.Extensions.Logging.Abstractions.NullLogger<Storage.BuildLibrary>.Instance);
        await library.SaveAsync(Guide);
        var again = new Storage.BuildLibrary(new BuildsOptions { DataFolder = folder }, Microsoft.Extensions.Logging.Abstractions.NullLogger<Storage.BuildLibrary>.Instance);
        await again.LoadAsync();

        var saved = Assert.Single(again.Guides);
        foreach (var guide in new[] { saved, DaggerGuide.Import() })
        {
            foreach (var level in new[] { 60, 80, 100 }) Assert.Equal(Overkill, Sample.GetAdvice(Shadow(level, Overkill), guide).Stage.Id);
        }

        Assert.Equal(Guide.Notes[0].Marks, saved.Notes[0].Marks);
        Assert.Equal(Guide.Stages[5].GemPriority, saved.Stages[5].GemPriority);
    }

    [Fact]
    public async Task AGuideSavedByAnOlderVersionGetsItsOptionalStage()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var old = Guide with
        {
            FormatVersion = 0,
            Stages = Guide.Stages.Select(x => x with { IsOptional = false }).ToList(),
        };
        await Storage.JsonFile.WriteAsync(Path.Combine(folder, "guides", "old.json"), old);
        var library = new Storage.BuildLibrary(new BuildsOptions { DataFolder = folder }, Microsoft.Extensions.Logging.Abstractions.NullLogger<Storage.BuildLibrary>.Instance);
        await library.LoadAsync();

        var guide = Assert.Single(library.Guides);
        Assert.True(guide.Stages[5].IsOptional);
        Assert.True(guide.IsOutdated);
    }

    [Fact]
    public void AllGemsAreKnown()
    {
        var skills = Guide.FindStage(Overkill)!.Skills;

        Assert.Equal(DaggerGuide.OverkillSkills.Select(x => x.Name), skills.Select(x => x.Name));
        foreach (var skill in skills)
        {
            Assert.NotNull(skill.GemId);
            foreach (var support in skill.Supports) Assert.NotNull(support.GemId);
        }

        // This one has another name in the data, and the next tier must not be taken for it.
        Assert.Contains("SupportGemInterludeTwo", skills[9].Supports[2].GemId);
        Assert.Equal((WeaponSets.Set1, WeaponSets.Set2), (skills[0].WeaponSets, skills[1].WeaponSets));
        Assert.Equal(["Whirling Blades", "Viper Strike", "Ethereal Knives"], Guide.FindStage(Overkill)!.GemPriority.Select(x => x.Name));
    }

    [Fact]
    public void AllItemsAreKnown()
    {
        var stage = Guide.FindStage(Overkill)!;

        Assert.Equal([GearSlot.Gloves, GearSlot.Amulet, GearSlot.Ring1, GearSlot.Ring2, GearSlot.Weapon1, GearSlot.Boots, GearSlot.Offhand1, GearSlot.Helmet, GearSlot.Offhand2, GearSlot.Belt, GearSlot.BodyArmour], stage.GearPriority);
        foreach (var item in stage.Gear) Assert.NotNull(item.ItemClass);
        foreach (var item in stage.Gear.Where(x => stage.GearPriority.Contains(x.Slot))) Assert.StartsWith("https://www.pathofexile.com/trade2/", item.TradeUrl);
        Assert.Equal(["Pale Sovereign's Demand", "Prism of Belief", null, null], stage.Jewels.Select(x => x.UniqueName));
        Assert.All(stage.Jewels.Take(2), x => Assert.Equal("Diamond", x.BaseType));
        Assert.Contains("Lesser Impact Affinity", stage.Jewels[0].Note);
        Assert.Contains("Diamond first", stage.GetGear(GearSlot.Belt).Single().Note);

        var amulet = stage.GetGear(GearSlot.Amulet).Single();
        Assert.Equal("Remorseless", amulet.Anointment);
        Assert.Equal(["Ire", "Ire", "Guilt"], amulet.Emotions);
    }

    [Fact]
    public void WantedItemsAreInOrder()
    {
        var items = Sample.Advisor.GetWantedItems(Guide, Shadow(70), Guide.FindStage(Overkill));

        Assert.Equal(DaggerGuide.OverkillGear.Select(x => x.Name), items.Take(11).Select(x => x.Name));
        Assert.Equal(Enumerable.Range(1, items.Count), items.Select(x => x.Place));
        Assert.Equal(items.Count, items.Select(x => x.Id).Distinct().Count());
        Assert.Equal((WantedKind.Gear, GearSlot.Gloves, true, "Gloves"), (items[0].Kind, items[0].Slot, items[0].IsUnique, items[0].ItemClass));
        Assert.Equal(new WantedRune("Desert Rune", 2), Assert.Single(items[10].Runes));
        Assert.Equal(2, items.First(x => x is { Kind: WantedKind.Jewel, Name: "Emerald" }).Count);
        Assert.Equal(["Tacati's Ire", "Uul-Netol's Embrace"], items.Where(x => x.Kind == WantedKind.Gem).Take(2).Select(x => x.Name));
        Assert.True(items.All(x => !x.IsOwned));
        Assert.Equal(2, items.Count(x => x.Kind == WantedKind.Flask));
        Assert.Equal(2, items.Count(x => x.Kind == WantedKind.Charm));
    }

    [Fact]
    public void AWornOrTickedItemIsOwned()
    {
        const string Ring = "Item Class: Rings\nRarity: Rare\nDoom Loop\nAmethyst Ring\n--------\nItem Level: 80\n--------\n+95 to maximum Life\n+30% to Fire Resistance";
        var character = Shadow(70) with
        {
            Equipment = new Dictionary<GearSlot, string> { [GearSlot.Ring1] = Ring },
            DoneSteps = new HashSet<string> { "item:jewel:prismofbelief" },
        };

        var items = Sample.Advisor.GetWantedItems(Guide, character, Guide.FindStage(Overkill));

        Assert.Equal(["Amethyst Ring", "Prism of Belief"], items.Where(x => x.IsOwned).Select(x => x.Name));
        Assert.Equal("Doom Loop", items.First(x => x.Slot == GearSlot.Ring1).Equipped!.Name);
    }

    [Fact]
    public void TheStageListSaysHowFarItIs()
    {
        var gem = Sample.GameData.FindGem("Whirling Blades")!.Id;
        var stages = Sample.Advisor.GetStages(Guide, Shadow(70, Overkill) with
        {
            Gems = new Dictionary<string, int> { [gem] = 19 },
        });

        Assert.Equal(Guide.Stages.Select(x => x.Id), stages.Select(x => x.Stage.Id));
        Assert.Equal(Overkill, Assert.Single(stages, x => x.IsCurrent).Stage.Id);
        Assert.Equal("3", Assert.Single(stages, x => x.FitsLevel).Stage.Id);

        // Ten skills with 48 supports, and one of the skills comes with the dagger.
        Assert.Equal(new Progress(1, 57), stages[5].Gems);
        Assert.Equal(new Progress(0, 11), stages[5].Gear);
        Assert.False(stages[5].IsGearKnown);
    }

    [Fact]
    public void OverkillIsComparedWithMaps()
    {
        var comparison = Sample.Advisor.CompareWith(Guide, Shadow(80), Overkill)!;

        Assert.Equal(("3", Overkill), (comparison.Change.From.Id, comparison.Change.To.Id));
        Assert.Contains("Remnants of Kalguur", comparison.Change.NewSkills.Select(x => x.Name));
        Assert.Contains("Inner Rage", comparison.Change.ChangedSkills.First(x => x.Skill.Name == "Whirling Blades").AddedSupports);
        Assert.Contains("Mageblood", comparison.OpenItems.Select(x => x.Name));
        Assert.Equal(20, comparison.Change.NewPassives.Count);
        Assert.Equal(150, comparison.Overview.Spirit);

        // The page of the guide shows the same numbers for its gems, with 5 more for the curse inside of Blasphemy.
        Assert.Equal(new AttributeValues(55, 110, 70), comparison.SupportAttributes);
        Assert.Null(Sample.Advisor.CompareWith(Guide, Shadow(80), "nothing"));
    }

    [Fact]
    public void GemsThatAreKeptLowGetNoUpgrade()
    {
        var gems = Sample.GameData.Gems.ToDictionary(x => x.Id, _ => 12);
        var steps = Sample.GetAdvice(Shadow(90, Overkill) with { Gems = gems }, Guide).AllSteps.Where(x => x.Kind == StepKind.GemUpgrade).Select(x => x.Title).ToList();

        Assert.Equal("Whirling Blades to level 20", steps[0].Replace("19", "20"));
        Assert.DoesNotContain(steps, x => x.StartsWith("Blasphemy") || x.StartsWith("Herald of Blood"));
    }

    [Fact]
    public void RunesAndAnointmentsAreSteps()
    {
        const string Jacket = "Item Class: Body Armours\nRarity: Rare\nDoom Shell\nReckoner Jacket\n--------\nItem Level: 80\n--------\n+95 to maximum Life\n+30% to Fire Resistance";
        const string Amulet = "Item Class: Amulets\nRarity: Rare\nDoom Charm\nSolar Amulet\n--------\nItem Level: 80\n--------\nAllocates Remorseless (enchant)\n--------\n+95 to maximum Life";
        var character = Shadow(80, Overkill);
        var before = Sample.GetAdvice(character, Guide).AllSteps;
        var after = Sample.GetAdvice(character with { Equipment = new Dictionary<GearSlot, string> { [GearSlot.BodyArmour] = Jacket, [GearSlot.Amulet] = Amulet } }, Guide).AllSteps;

        Assert.Equal("On your amulet, with Ire, Ire, Guilt.", Assert.Single(before, x => x.Kind == StepKind.Anoint).Detail);
        Assert.DoesNotContain(before, x => x.Kind == StepKind.Runes);
        Assert.True(Assert.Single(after, x => x.Kind == StepKind.Anoint).IsDone);
        Assert.Equal("2x Desert Rune", Assert.Single(after, x => x.Kind == StepKind.Runes).Detail);
    }

    [Fact]
    public void LootFiltersAndSearchesAreFound()
    {
        var notes = GuideContent.GetNotes(Guide, Guide.FindStage(Overkill)).ToList();

        Assert.Equal(["leveling filter", "strict one"], GuideContent.GetLootFilters(notes).Select(x => x.Label));
        Assert.Equal("https://pathofexile2.com/my-account/item-filters/AAAA1111", GuideContent.GetLootFilters(notes)[0].Url);
        Assert.Equal(new GuideSearchString("Paste this into the search of a vendor", $"\"{DaggerGuide.SearchString}\""), Assert.Single(GuideContent.GetSearchStrings(notes)));
    }

    [Fact]
    public void TextsStayWithTheirStage()
    {
        var stage = Guide.FindStage(Overkill)!;

        Assert.Equal(["💀Overkill", "Gear", "Itemization", "Skills", "Skill rotation", "Passives"], stage.Notes.Select(x => x.Title));
        Assert.Contains("Nothing in here is needed.", stage.Notes[0].Text);
        Assert.Equal([GuideTopic.General, GuideTopic.Gear, GuideTopic.General, GuideTopic.Skills, GuideTopic.General, GuideTopic.Passives], stage.Notes.Select(x => x.Topic));
        Assert.Equal(["Overview", "Strengths"], Guide.Notes.Select(x => x.Title));
    }

    [Theory]
    [InlineData("passiveTree")]
    [InlineData("equipment")]
    [InlineData("skillGems")]
    public void AMissingPartOfOverkillKeepsTheRest(string part)
    {
        foreach (var empty in new Func<JsonNode?>[] { () => null, () => new JsonObject(), () => "text", () => 3, () => new JsonArray(1, null, "a") })
        {
            var guide = DaggerGuide.Import(x => DaggerGuide.GetVariant(x, Overkill)[part] = empty());

            Assert.Equal(6, guide.Stages.Count);
            foreach (var level in new[] { 1, 50, 100 })
            {
                var advice = Sample.GetAdvice(Shadow(level, Overkill), guide);
                Assert.Equal(Overkill, advice.Stage.Id);
                Assert.NotNull(Sample.Advisor.CompareWith(guide, Shadow(level), Overkill));
            }
        }
    }

    [Fact]
    public void StrangeValuesDontBreakTheImport()
    {
        // Every value of the variant is taken out, and replaced by something of another kind, one after the other.
        var paths = new List<string>();
        Collect(DaggerGuide.GetVariant(DaggerGuide.CreateDocument(), Overkill), "", paths);
        Assert.True(paths.Count > 300);
        foreach (var path in paths.Where((_, i) => i % 3 == 0))
        {
            foreach (var value in new Func<JsonNode?>[] { () => null, () => 7, () => new JsonArray(null, 1, "x", new JsonObject()) })
            {
                var guide = DaggerGuide.Import(x => Replace(DaggerGuide.GetVariant(x, Overkill), path.Split('/'), value()));

                Assert.True(guide.Stages.Count == 6, path);
                var stage = guide.Stages.First(x => x.Name.Contains("Overkill") || x.Name.StartsWith("Stage"));
                Assert.Equal(stage.Id, Sample.GetAdvice(Shadow(90, stage.Id), guide).Stage.Id);
            }
        }

        static void Collect(JsonNode node, string path, List<string> paths)
        {
            var children = node is JsonObject o ? o.Select(x => (x.Key, x.Value)) : node is JsonArray a ? a.Select((x, i) => (i.ToString(), x)) : [];
            foreach (var (key, value) in children)
            {
                var own = path.Length == 0 ? key : $"{path}/{key}";
                paths.Add(own);
                if (value != null) Collect(value, own, paths);
            }
        }

        static void Replace(JsonNode node, string[] path, JsonNode? value)
        {
            foreach (var part in path[..^1]) node = node is JsonArray list ? list[int.Parse(part)]! : node[part]!;
            if (node is JsonArray array) array[int.Parse(path[^1])] = value;
            else node[path[^1]] = value;
        }
    }

    [Fact]
    public void IdsCanBeNumbers()
    {
        var guide = DaggerGuide.Import(x =>
        {
            foreach (var variant in x["data"]!["buildVariants"]!["values"]!.AsArray()) variant!["id"] = int.Parse(variant["id"]!.ToString());
            foreach (var info in x["content"]![0]!["data"]!["childrenVariants"]!.AsArray()) info!["id"] = int.Parse(info["id"]!.ToString());
        });

        Assert.Equal(DaggerGuide.Variants.Select(x => (x.Id, x.Name)), guide.Stages.Select(x => (x.Id, x.Name)));
    }

    [Theory]
    [InlineData("Ascendancy Node Order: Expert Planning, Maligaro's Workshop", 58418)]
    [InlineData("Ascendancy priority\n- Expert Planning (first lab)\n- Something else\n- Maligaro's Workshop - for the impales", 58418)]
    [InlineData("Ascendancy order:\n1. Maligaro's Workshop\n2. Expert Planning", 29322)]
    [InlineData("Nothing about it: Expert Planning, Maligaro's Workshop", 29322)]
    public void TheAscendancyFollowsTheAuthorsWords(string text, int first)
    {
        var guide = DaggerGuide.Import(x => x["content"]!.AsArray().First(w => w!["id"]!.ToString() == "tree-4")!["data"]!["description"] = text);

        var order = guide.FindStage(Overkill)!.AscendancyPassives.Select(x => x.NodeId).ToList();
        Assert.Equal(4, order.Count);
        Assert.Equal(first, order.First(x => x is 58418 or 29322));
        Assert.True(Sample.IsConnected(order, [Sample.GameData.FindAscendancy("Infiltrator")!.StartNodeId]));
    }

    [Fact]
    public void OtherTabsWithTheSameIdsAreNoStages()
    {
        var guide = DaggerGuide.Import(x => x["content"]!.AsArray().Insert(0, new JsonObject
        {
            ["id"] = "faq",
            ["data"] = new JsonObject { ["childrenVariants"] = new JsonArray(new JsonObject { ["id"] = "4", ["title"] = "Question" }, new JsonObject { ["id"] = "0", ["title"] = "Answer" }) },
        }));

        Assert.Equal(DaggerGuide.Variants.Select(x => x.Name), guide.Stages.Select(x => x.Name));
    }

    [Fact]
    public void TheTabsOfThePageGiveNamesAndOrderWhenTheDataHasNone()
    {
        var document = DaggerGuide.CreateDocument();
        document["content"] = new JsonArray();
        var content = new JsonObject
        {
            ["sidekick"] = 1,
            ["url"] = DaggerGuide.Url,
            ["loaded"] = DaggerGuide.Url,
            ["tabs"] = new JsonObject(DaggerGuide.Variants.OrderBy(x => x.Id).Select(x => KeyValuePair.Create(x.Id, (JsonNode?)x.Name))),
            ["tabOrder"] = new JsonArray(DaggerGuide.Variants.Select(x => (JsonNode)x.Id).ToArray()),
            ["state"] = new JsonObject { ["doc"] = new JsonObject { ["data"] = document } },
        };

        var guide = Fakes.CreateImporter().ImportPage(DaggerGuide.Url, content.ToJsonString()).Guide!;

        Assert.Equal(DaggerGuide.Variants.Select(x => x.Name), guide.Stages.Select(x => x.Name));
    }

    [Fact]
    public void AVariantWithoutAnythingHasItsPlace()
    {
        var guide = DaggerGuide.Import(x =>
        {
            foreach (var part in new[] { "passiveTree", "equipment", "skillGems", "customTrees", "genericBuilder" }) DaggerGuide.GetVariant(x, Overkill).Remove(part);
        });

        Assert.Equal("💀Overkill", guide.Stages[5].Name);
        Assert.NotEmpty(guide.Stages[5].Notes);
        Assert.NotNull(Sample.GetAdvice(Shadow(90, Overkill), guide));
    }

    [Theory]
    [InlineData("Endgame", "Overkill", true)]
    [InlineData("Maps", "Optional", true)]
    [InlineData("Endgame (budget)", "Endgame (expensive)", true)]
    [InlineData("Level 44+", "Luxury version", true)]
    [InlineData("Early Maps", "Just for fun", true)]
    [InlineData("Leveling", "Expensive", false)]
    [InlineData("Maps", "Endgame", false)]
    [InlineData("Maps", "Leveling (optional)", false)]
    public void LuxuryStagesAreOptional(string first, string second, bool isOptional)
    {
        var stages = new Import.GuideFinisher(Fakes.GameData, Fakes.Campaign).WithLevels([new BuildStage { Id = "b", Name = second }, new BuildStage { Id = "a", Name = first }]);

        Assert.Equal(isOptional, stages.First(x => x.Id == "b").IsOptional);
        Assert.False(stages.First(x => x.Id == "a").IsOptional);
        if (isOptional) Assert.Equal(["a", "b"], stages.Select(x => x.Id));
    }
}
