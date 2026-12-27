using System.Text.Json.Nodes;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

public class GuideMentionTests
{
    private const string Text = "Boots: speed first\nDuring the campaign wear anything.\nLook for on rings:\n- Flat damage\n- Life\nOther things:\n- Daggers need Extracts\n- Shroud gives stealth, use it often";

    private static IEnumerable<string> Find(string text, GearSlot slot, params StageItem[] gear) => Lines(GuideMentions.Find(new BuildGuide(), new BuildStage { Gear = gear, Notes = [new GuideNote("Gear", text)] }, slot));

    private static IEnumerable<string> Lines(IEnumerable<GuideMention> mentions) => mentions.SelectMany(x => x.Blocks).Select(GuideMentions.GetText);

    [Fact]
    public void SlotsGetTheirLines()
    {
        Assert.Equal(["Boots: speed first"], Find(Text, GearSlot.Boots));
        Assert.Equal(["Look for on rings:", "Flat damage", "Life"], Find(Text, GearSlot.Ring2));
        Assert.Empty(Find(Text, GearSlot.Belt));
    }

    [Fact]
    public void EachWeaponSetHasItsOwnWeapon()
    {
        StageItem[] gear = [new StageItem { Slot = GearSlot.Weapon1, ItemClass = "Daggers" }, new StageItem { Slot = GearSlot.Weapon2, ItemClass = "Bows" }];

        Assert.Equal(["Other things:", "Daggers need Extracts"], Find(Text, GearSlot.Weapon1, gear));
        Assert.Empty(Find(Text, GearSlot.Weapon2, gear));
    }

    [Fact]
    public void WhatTheItemAlreadySaysIsNotRepeated() => Assert.Empty(Find("Mageblood: take one kind", GearSlot.Belt, new StageItem { Slot = GearSlot.Belt, UniqueName = "Mageblood", Note = "Mageblood: take one kind" }));

    [Fact]
    public void GemsAreFoundWithoutTheirLevel()
    {
        var stage = new BuildStage { Notes = [new GuideNote("Skills", "Take Brutality early.\nNothing else.")] };

        Assert.Equal(["Take Brutality early."], Lines(GuideMentions.Find(new BuildGuide(), stage, ["Brutality II"])));
    }

    [Theory]
    [InlineData("Itemization", GuideTopic.Gear)]
    [InlineData("Skill rotation", GuideTopic.Skills)]
    [InlineData("Ascendancy", GuideTopic.Passives)]
    [InlineData("Overview", GuideTopic.General)]
    public void TitlesSayTheTopic(string title, GuideTopic topic) => Assert.Equal(topic, GuideContent.GetTopic(new GuideNote(title, "x")));

    [Fact]
    public void TextsOfSeveralStagesAreInAllOfThem()
    {
        var guide = DaggerGuide.Import(document =>
        {
            foreach (var tab in document["content"]!.AsArray()[0]!["data"]!["childrenVariants"]!.AsArray()) tab!["childrenIds"] = new JsonArray("text-0");
        });

        Assert.All(guide.Stages, x => Assert.Contains(x.Notes, note => note.Title == "Itemization"));
    }
}
