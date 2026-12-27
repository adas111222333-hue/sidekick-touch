using System.Text.Json;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Import;
using Xunit;

namespace Sidekick.Builds.Tests;

public class GuideTextTests
{
    private static GuideNote Read(string html) => RichText.ReadHtml(html).ToNote("Title");

    [Fact]
    public void LinksOfHtmlAreKept()
    {
        var note = Read("<h2>Loot</h2><p>Get <a class=\"x\" href=\"https://a.example/?x=1&amp;y=2\">my <b>filter</b></a> &amp; <strong>go</strong>.</p><ul><li>One</li><li>Two</li></ul>");

        Assert.Equal("Loot\n\nGet my filter & go.\n\n- One\n- Two", note.Text);
        Assert.Equal([new GuideLink("my filter", "https://a.example/?x=1&y=2")], GuideContent.GetLinks([note]));

        var blocks = GuideBlock.Read(note);
        Assert.Equal([GuideBlockKind.Heading, GuideBlockKind.Paragraph, GuideBlockKind.Item, GuideBlockKind.Item], blocks.Select(x => x.Kind));
        Assert.Equal(["Get ", "my filter", " & ", "go", "."], blocks[1].Runs.Select(x => x.Text));
        Assert.True(blocks[1].Runs[3].IsBold);
        Assert.Equal("One", Assert.Single(blocks[2].Runs).Text);
    }

    [Fact]
    public void AddressesInTheTextAreLinksToo()
    {
        var note = Read("See https://pobb.in/abc, or (https://b.example/x).");

        Assert.Equal(["https://pobb.in/abc", "https://b.example/x"], GuideContent.GetLinks([note]).Select(x => x.Url));
        Assert.Equal("See https://pobb.in/abc, or (https://b.example/x).", string.Concat(Assert.Single(GuideBlock.Read(note)).Runs.Select(x => x.Text)));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("mailto:a@example.com")]
    [InlineData("#top")]
    [InlineData("")]
    public void OtherAddressesAreNoLinks(string address)
    {
        var note = Read($"<p><a href=\"{address}\">Tap here</a></p>");

        Assert.Equal("Tap here", note.Text);
        Assert.Empty(note.Marks);
    }

    [Fact]
    public void LinksOnTheSiteItselfGetItsAddress()
    {
        Assert.Equal("https://mobalytics.gg/poe-2/builds/x", GuideContent.GetLinks([Read("<a href=\"/poe-2/builds/x\">My other build</a>")])[0].Url);
    }

    [Fact]
    public void ListsInListsAndNumbersAreRead()
    {
        using var document = JsonDocument.Parse("""
            { "root": { "children": [
              { "type": "paragraph", "children": [ { "type": "text", "text": "Order:" , "format": 1 } ] },
              { "type": "list", "listType": "number", "children": [
                { "type": "listitem", "children": [ { "type": "text", "text": "First" } ] },
                { "type": "listitem", "children": [ { "type": "list", "listType": "bullet", "children": [ { "type": "listitem", "children": [ { "type": "text", "text": "Inside" } ] } ] } ] },
                { "type": "listitem", "children": [ { "type": "text", "text": "Second" } ] } ] },
              { "type": "list", "listType": "bullet", "children": [ { "type": "listitem", "children": [ { "type": "autolink", "url": "https://c.example", "children": [ { "type": "text", "text": "c.example" } ] } ] } ] } ] } }
            """);
        var note = RichText.ReadJson(document.RootElement).ToNote("x");

        Assert.Equal("Order:\n1. First\n◦ Inside\n2. Second\n- c.example", note.Text);
        Assert.Equal([GuideBlockKind.Paragraph, GuideBlockKind.Paragraph, GuideBlockKind.SubItem, GuideBlockKind.Paragraph, GuideBlockKind.Item], GuideBlock.Read(note).Select(x => x.Kind));
        Assert.Equal(new TextMark(0, 6, TextMarkKind.Bold), note.Marks[0]);
        Assert.Equal("https://c.example/", note.Marks[1].Url);
    }

    [Theory]
    [InlineData("Vendor search: \"adds|nt sp|lee sk\"", "Vendor search", "\"adds|nt sp|lee sk\"")]
    [InlineData("Paste “fire res|um life” in the box", "Paste", "\"fire res|um life\"")]
    [InlineData("Boots: ent sp|um life|resis", "Boots", "\"ent sp|um life|resis\"")]
    [InlineData("\"(2[5-9]|30)% increased mov\" \"resis\"", "Title", "\"(2[5-9]|30)% increased mov\" \"resis\"")]
    [InlineData("- !\"corrupted|mirrored\"", "Title", "!\"corrupted|mirrored\"")]
    public void SearchesAreFound(string line, string label, string text)
    {
        Assert.Equal(new GuideSearchString(label, text), Assert.Single(GuideContent.GetSearchStrings([new GuideNote("Title", line)])));
    }

    [Theory]
    [InlineData("Life | Mana | Spirit")]
    [InlineData("Use \"Whirling Blades\" first")]
    [InlineData("Fire/Cold|Lightning")]
    [InlineData("See https://a.example/a|b|c")]
    public void OtherTextsAreNoSearches(string line)
    {
        Assert.Empty(GuideContent.GetSearchStrings([new GuideNote("Title", line)]));
    }

    [Fact]
    public void AHeadingNamesTheSearchBelowIt()
    {
        var note = new GuideNote("Title", "Weapons\n\"adds|ed phys\"\nBoots:\n\"ent sp|resis\"");

        Assert.Equal(["Weapons", "Boots"], GuideContent.GetSearchStrings([note]).Select(x => x.Label));
    }

    [Fact]
    public void DamagedMarksDontBreakAText()
    {
        var note = new GuideNote("Title", "Short text")
        {
            Marks = [new TextMark(5, 100, TextMarkKind.Link, "https://a.example"), new TextMark(-3, 4, TextMarkKind.Bold), new TextMark(0, 0, TextMarkKind.Heading)],
        };

        Assert.Equal("Short text", Assert.Single(Assert.Single(GuideBlock.Read(note)).Runs).Text);
        Assert.Empty(GuideContent.GetLinks([note]));
    }
}
