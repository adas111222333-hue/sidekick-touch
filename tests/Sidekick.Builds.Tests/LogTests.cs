using Sidekick.Builds.Characters;
using Xunit;

namespace Sidekick.Builds.Tests;

public class LogTests
{
    private const string Prefix = "2026/12/20 21:03:11 123456789 cffb0719 ";

    private static string Info(string text) => $"{Prefix}[INFO Client 1234] {text}";

    private static string Area(string id, int level) => $"{Prefix}[DEBUG Client 1234] Generating level {level} area \"{id}\" with seed 12345";

    private static string Login => Info("Async connecting to fra01.login.pathofexile2.com:21360");

    private static CharacterBook Play(params string[] lines)
    {
        var book = new CharacterBook(Fakes.GameData, Fakes.Campaign);
        foreach (var line in lines)
        {
            if (LogLineParser.Parse(line) is { } parsed) book.Apply(parsed);
        }

        return book;
    }

    [Theory]
    [InlineData(": Smuk (Duelist) is now level 12", "Smuk", "Duelist", 12)]
    [InlineData(": Öhrchen (Hexe) ist jetzt Stufe 7", "Öhrchen", "Hexe", 7)]
    [InlineData(": 전사(워리어)의 레벨이 31이(가) 되었습니다", "전사", "워리어", 31)]
    public void LevelUpsAreFoundInEveryLanguage(string text, string name, string className, int level)
    {
        var parsed = LogLineParser.Parse(Info(text));

        Assert.Equal(LogEventKind.LevelUp, parsed?.Kind);
        Assert.Equal(name, parsed?.Text);
        Assert.Equal(className, parsed?.ClassName);
        Assert.Equal(level, parsed?.Level);
    }

    [Theory]
    [InlineData("#Someone: Smuk (Duelist) is now level 12")]
    [InlineData("@From Someone: Smuk (Duelist) is now level 12")]
    [InlineData("Una: Take this. It is yours (now) 12")]
    [InlineData("[SCENE] Set Source [(null)]")]
    [InlineData("[SHADER] Delay: OFF")]
    public void ChatAndOtherLinesAreIgnored(string text) => Assert.Null(LogLineParser.Parse(Info(text)));

    [Fact]
    public void AreasAndPassivesAreRead()
    {
        var area = LogLineParser.Parse(Area("G1_4", 4));
        var taken = LogLineParser.Parse(Info("Successfully allocated passive skill id: armour_and_evasion2, name: Armour and Evasion"));
        var refunded = LogLineParser.Parse(Info("Successfully unallocated passive skill id: armour_and_evasion2, name: Armour and Evasion"));

        Assert.Equal(("G1_4", 4), (area!.Id, area.Level));
        Assert.Equal((LogEventKind.PassiveTaken, "armour_and_evasion2"), (taken!.Kind, taken.Id));
        Assert.Equal(LogEventKind.PassiveRefunded, refunded!.Kind);
    }

    [Fact]
    public void ANewCharacterIsFollowedFromTheStart()
    {
        var book = Play(
            Login,
            Area("G1_1", 1),
            Info(": Smuk (Duelist) is now level 2"),
            Info("Successfully allocated passive skill id: armour_and_evasion2, name: Armour and Evasion"),
            Area("G1_4", 4),
            Info("[SCENE] Set Source [The Grelwood]"),
            Info(": Smuk has been slain."),
            Info(": Smuk (Master at Arms) is now level 23"));

        var character = book.Current!;
        Assert.Equal("Smuk", character.Name);
        Assert.Equal(23, character.Level);
        Assert.Equal("Duelist", character.ClassName);
        Assert.Equal("Master at Arms", character.Ascendancy);
        Assert.Equal("G1_4", character.AreaId);
        Assert.Equal(1, character.HighestAct);
        Assert.Equal(1, character.Deaths);
        Assert.Contains(59779, character.Passives.Keys);
        Assert.True(character.PassivesAreComplete);
    }

    [Fact]
    public void WhatHappensAfterALoginMovesToTheRightCharacter()
    {
        var book = Play(
            Login,
            Info(": First (Witch) is now level 30"),
            Area("G2_1", 16),
            Login,
            Area("G1_2", 2),
            Info("Successfully allocated passive skill id: armour_and_evasion2, name: Armour and Evasion"),
            Info(": Second (Duelist) is now level 3"));

        Assert.Equal("Second", book.Current?.Name);
        Assert.Equal("G1_2", book.Current?.AreaId);
        Assert.Contains(59779, book.Current!.Passives.Keys);
        Assert.Equal("G2_1", book.Find("first")?.AreaId);
        Assert.Empty(book.Find("first")!.Passives);
    }

    [Fact]
    public void LevelUpsOfFriendsAreIgnored()
    {
        var book = Play(
            Login,
            Info(": Smuk (Duelist) is now level 12"),
            Info(": Friend (Witch) is now level 13"),
            Info(": Smuk (Duelist) is now level 13"),
            Info(": Friend (Witch) is now level 14"));

        Assert.Equal("Smuk", book.Current?.Name);
        Assert.Single(book.All);
    }

    [Fact]
    public void KnownPlayersInThePartyAreIgnoredAfterALogin()
    {
        var book = Play(
            Info(": Smuk (Duelist) is now level 12"),
            Login,
            Info(": Friend has joined the area."),
            Info(": Friend (Witch) is now level 13"));

        Assert.Equal("Smuk", book.Current?.Name);
    }

    [Fact]
    public void RewardsInTheLogAreTicked()
    {
        var book = Play(
            Info(": Smuk (Duelist) is now level 12"),
            Area("G1_12", 11),
            Info(": You have received +30 to Spirit."));

        Assert.True(book.Current!.Rewards["a1-freythorn"].FromLog);
    }

    [Fact]
    public void ARefundOfAnUnknownPassiveMeansSomethingIsMissing()
    {
        var book = Play(
            Info(": Smuk (Duelist) is now level 2"),
            Info("Successfully unallocated passive skill id: armour_and_evasion2, name: Armour and Evasion"));

        Assert.False(book.Current!.PassivesAreComplete);
    }

    [Fact]
    public void TheEndgameIsNoticed()
    {
        var book = Play(Info(": Smuk (Duelist) is now level 65"), Area("MapCrypt", 66));

        Assert.True(book.Current!.ReachedEndgame);
    }
}
