using Xunit;

namespace Sidekick.Game.Parser.Tests.Poe2;

/// <summary>
/// Build guides write stats a little different than the game.
/// </summary>
[Collection(Collections.Poe2EnglishFixture)]
public class GuideStatTests(Poe2EnglishFixture fixture)
{
    [Theory]
    [InlineData("Adds # to # Lightning Damage to Attacks", "explicit.stat_1754445556")]
    [InlineData("adds # to # lightning damage to attacks", "explicit.stat_1754445556")]
    [InlineData("+# to Maximum Life", "explicit.stat_3299347043")]
    [InlineData("# to maximum Life", "explicit.stat_3299347043")]
    public void FindsStatsWithOtherCapitalLetters(string text, string tradeId)
    {
        Assert.Contains(tradeId, fixture.StatParser.FindInvariant(text).SelectMany(x => x.TradeIds ?? []));
    }

    [Fact]
    public void FindsNothingForOtherTexts() => Assert.Empty(fixture.StatParser.FindInvariant("Kills everything"));
}
