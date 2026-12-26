using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Games;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Import;
using Sidekick.Builds.Models;
using Sidekick.Builds.Storage;
using Xunit;

namespace Sidekick.Builds.Tests;

public sealed class TrackerTests : IDisposable
{
    private readonly string home = Directory.CreateTempSubdirectory("sidekick-home-").FullName;

    private int seconds;

    private string Data => Path.Combine(home, "data");

    public void Dispose() => Directory.Delete(home, true);

    private BuildsOptions CreateOptions() => new()
    {
        DataFolder = Data,
        HomeFolder = home,
        LogInterval = TimeSpan.FromMilliseconds(20),
    };

    private CharacterTracker CreateTracker()
    {
        var options = CreateOptions();
        return new CharacterTracker(options, new GameFolders(options), Fakes.GameData, Fakes.Campaign, NullLogger<CharacterTracker>.Instance);
    }

    /// <summary>A line as the game writes it.</summary>
    private string Line(string text, string kind = "INFO") => $"2026/12/20 18:{seconds / 60:00}:{seconds++ % 60:00} 1234567 3ef232c2 [{kind} Client 312] {text}\r\n";

    private static string Mkdir(params string[] parts) => Directory.CreateDirectory(Path.Combine(parts)).FullName;

    private string CreateLog(string content = "")
    {
        var log = Path.Combine(Mkdir(home, ".local", "share", "Steam", "steamapps", "common", "Path of Exile 2", "logs"), "Client.txt");
        File.WriteAllText(log, content);
        return log;
    }

    private static async Task<bool> WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 500 && !condition(); i++) await Task.Delay(10);
        return condition();
    }

    [Fact]
    public async Task CharacterOfASite_TakesOverWhatThePlayerSetBefore()
    {
        using var tracker = CreateTracker();
        var placeholder = await tracker.AddAsync("My character", "Ranger", 1);
        await tracker.UpdateAsync(placeholder.Id, x => x with
        {
            GuideId = "guide",
        });

        var character = await tracker.ApplySnapshotAsync(null, new CharacterSnapshot
        {
            Name = "SmukArrows",
            Url = "https://mobalytics.gg/poe-2/profile/smuk/characters/SmukArrows",
            Level = 14,
            Gems = [new SnapshotGem("gem", "Gem", 5, 0, null)],
        });

        Assert.Equal("guide", character.GuideId);
        Assert.Equal("SmukArrows", Assert.Single(tracker.Characters).Name);

        // The site is behind the game: it knows an older level, and no levels of gems.
        await tracker.SetLevelAsync(character.Id, 16);
        character = await tracker.ApplySnapshotAsync(null, new CharacterSnapshot
        {
            Name = "SmukArrows",
            Level = 15,
            Gems = [new SnapshotGem("gem", "Gem", 0, 0, null)],
        });

        Assert.Equal(16, character.Level);
        Assert.Equal(5, character.Gems["gem"]);
        Assert.Equal("https://mobalytics.gg/poe-2/profile/smuk/characters/SmukArrows", character.ProfileUrl);
    }

    [Fact]
    public async Task ASiteThatIsBehindDoesNotTakePassivesAway()
    {
        using var tracker = CreateTracker();
        await tracker.ApplySnapshotAsync(null, new CharacterSnapshot
        {
            Name = "SmukArrows",
            Level = 14,
            Passives = new Dictionary<int, int> { [1] = 0, [2] = 0 },
        });
        var id = tracker.Current!.Id;

        // Two levels later in the game, with one passive given back and three taken.
        await tracker.UpdateAsync(id, x => x with
        {
            Level = 16,
            Passives = new Dictionary<int, int> { [1] = 0, [3] = 0, [4] = 0, [5] = 0 },
        });
        var character = await tracker.ApplySnapshotAsync(null, new CharacterSnapshot
        {
            Name = "SmukArrows",
            Level = 14,
            Passives = new Dictionary<int, int> { [1] = 0, [2] = 0 },
        });
        Assert.Equal([1, 3, 4, 5], character.Passives.Keys.Order());

        // Once the site is up to date, it is right again.
        character = await tracker.ApplySnapshotAsync(null, new CharacterSnapshot
        {
            Name = "SmukArrows",
            Level = 16,
            Passives = new Dictionary<int, int> { [1] = 0, [3] = 0, [4] = 0 },
        });
        Assert.Equal([1, 3, 4], character.Passives.Keys.Order());
    }

    [Fact]
    public void HalfLinesWaitForTheirEnd()
    {
        var log = CreateLog();
        var reader = new LogReader(log);
        var lines = new List<string>();
        var (first, second) = (Line(": first"), Line(": second"));

        File.AppendAllText(log, first + second[..60]);
        reader.Read(lines.Add);
        Assert.Single(lines);

        File.AppendAllText(log, second[60..]);
        reader.Read(lines.Add);
        Assert.Equal(2, lines.Count);
        Assert.Contains("second", lines[1]);
        Assert.False(reader.Read(lines.Add));
    }

    [Fact]
    public void ReadingGoesOnWhereItStopped()
    {
        var log = CreateLog(Line(": first"));
        var first = new LogReader(log);
        first.Read(_ => { });
        File.AppendAllText(log, Line(": second"));

        var second = new LogReader(log);
        var lines = new List<string>();
        Assert.True(second.TryResume(first.Position, first.Anchor));
        second.Read(lines.Add);
        Assert.Contains("second", Assert.Single(lines));

        // Another file at the same place, e.g. after the game was installed again.
        File.WriteAllText(log, Line(": something else") + Line(": longer than before"));
        Assert.False(new LogReader(log).TryResume(first.Position, first.Anchor));
    }

    [Fact]
    public void AnEmptiedLogIsReadFromTheStart()
    {
        var log = CreateLog(Line(": first") + Line(": second"));
        var reader = new LogReader(log);
        reader.Read(_ => { });

        File.WriteAllText(log, Line(": new"));
        var lines = new List<string>();
        reader.Read(lines.Add);

        Assert.Contains("new", Assert.Single(lines));
    }

    [Fact]
    public async Task TheLogIsFollowed()
    {
        var log = CreateLog(Line(": Smuk (Duelist) is now level 11"));
        using var tracker = CreateTracker();

        await tracker.StartAsync();
        Assert.True(await WaitForAsync(() => tracker.Current?.Level == 11));
        Assert.True(tracker.Status.IsRunning);
        Assert.Equal(log, tracker.Status.LogPath);

        File.AppendAllText(log, Line("Generating level 14 area \"G1_7\" with seed 12", "DEBUG") + Line(": Smuk (Duelist) is now level 12"));
        Assert.True(await WaitForAsync(() => tracker.Current is { Level: 12, AreaLevel: 14 }));

        await tracker.StopAsync();
        Assert.False(tracker.Status.IsRunning);
    }

    [Fact]
    public async Task EverythingIsKeptForTheNextStart()
    {
        CreateLog(Line(": Smuk (Duelist) is now level 11"));
        CharacterState before;
        using (var tracker = CreateTracker())
        {
            await tracker.StartAsync();
            Assert.True(await WaitForAsync(() => tracker.Current != null));
            await tracker.SetRewardAsync("smuk", Fakes.Campaign.Rewards[0].Id, true);
            await tracker.SetRewardAsync("smuk", Fakes.Campaign.Rewards.First(x => x.Options.Count > 1).Id, true, 1);
            await tracker.SetPassiveAsync("smuk", Sample.Nearest[0], true, 2);
            await tracker.SetEquipmentAsync("smuk", GearSlot.Ring1, "Item Class: Rings\n\"Größe\" <b>");
            await tracker.SetEquipmentAsync("smuk", GearSlot.Offhand2, "Item Class: Foci");
            before = (await tracker.UpdateAsync("smuk", x => x with
            {
                Ascendancy = "Knight",
                GuideId = "guide",
                PinnedStageId = "stage-2",
                DoneSteps = new HashSet<string> { "gem:x", "support:a:b" },
                Gems = new Dictionary<string, int>
                {
                    ["Metadata/Items/Gems/SkillGemSunder"] = 9,
                },
                Attributes = new AttributeValues(1, 2, 3),
                Spirit = 60,
                TrialsDone = 2,
                ReachedEndgame = true,
            }))!;
        }

        using var next = CreateTracker();
        await next.StartAsync();
        var after = next.Current!;

        Assert.Equal(["gem:x", "support:a:b"], after.DoneSteps.Order());
        Assert.Equal(before.Rewards.OrderBy(x => x.Key), after.Rewards.OrderBy(x => x.Key));
        Assert.Equal(before.Equipment.OrderBy(x => x.Key), after.Equipment.OrderBy(x => x.Key));
        Assert.Equal(before.Passives, after.Passives);
        Assert.Equal(before.Gems, after.Gems);

        // All the rest, also what is added to the record later.
        Assert.Equal(JsonSerializer.Serialize(before, BuildJson.Options), JsonSerializer.Serialize(after, BuildJson.Options));
        await next.StopAsync();
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\0\0\0\0")]
    [InlineData("{\"Characters\": null, \"LogPath\": 5}")]
    [InlineData("{\"Characters\": null}")]
    [InlineData("{\"Characters\": [null]}")]
    [InlineData("{\"Characters\": [{\"Id\": \"smuk\", \"Name\": \"Smu")]
    public async Task ABadFileOfCharactersDoesntStopTheStart(string content)
    {
        CreateLog(Line(": Smuk (Duelist) is now level 11"));
        var file = Path.Combine(Mkdir(Data), "characters.json");
        await File.WriteAllTextAsync(file, content);
        using var tracker = CreateTracker();

        await tracker.StartAsync();

        Assert.True(await WaitForAsync(() => tracker.Current?.Level == 11));
        await tracker.StopAsync();
        Assert.Contains("\"Smuk\"", await File.ReadAllTextAsync(file));
        if (File.Exists(file + ".bad")) Assert.Equal(content, await File.ReadAllTextAsync(file + ".bad"));
        Assert.Equal(content is not ("null" or "{\"Characters\": null}" or "{\"Characters\": [null]}"), File.Exists(file + ".bad"));
    }

    [Fact]
    public async Task ThePlayerCanChooseTheFolder()
    {
        var game = Mkdir(home, "elsewhere", "Path of Exile 2");
        File.WriteAllText(Path.Combine(Mkdir(game, "logs"), "Client.txt"), Line(": Smuk (Witch) is now level 5"));
        using var tracker = CreateTracker();

        Assert.False(await tracker.SetLogPathAsync(Path.Combine(home, "nothing")));
        Assert.True(await tracker.SetLogPathAsync(game));
        await tracker.StartAsync();

        Assert.True(await WaitForAsync(() => tracker.Current?.ClassName == "Witch"));
        Assert.True(tracker.Status.IsManualPath);
        await tracker.StopAsync();
    }

    [Fact]
    public void SteamIsFoundInAllItsPlaces()
    {
        var sd = Mkdir(home, "sdcard", "SteamLibrary");
        Mkdir(sd, "steamapps", "common", "Path of Exile 2", "logs");
        File.WriteAllText(Path.Combine(sd, "steamapps", "common", "Path of Exile 2", "logs", "Client.txt"), "");
        var flatpak = Mkdir(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam");
        Mkdir(flatpak, "steamapps");
        File.WriteAllText(Path.Combine(flatpak, "steamapps", "libraryfolders.vdf"), $$"""
            "libraryfolders"
            {
                "0" { "path" "{{flatpak}}" }
                "1" { "path" "{{sd}}" }
            }
            """);
        var folders = new GameFolders(CreateOptions());

        Assert.Contains(folders.FindSteamLibraries(), x => x.EndsWith("sdcard/SteamLibrary"));
        Assert.EndsWith("sdcard/SteamLibrary/steamapps/common/Path of Exile 2/logs/Client.txt", Assert.Single(folders.FindLogFiles()));
    }

    [Fact]
    public void TheDocumentsAreInTheProtonPrefix()
    {
        var steam = Mkdir(home, ".local", "share", "Steam");
        var documents = Mkdir(steam, "steamapps", "compatdata", GameFolders.SteamAppId, "pfx", "drive_c", "users", "steamuser", "Documents", "My Games", "Path of Exile 2");
        Mkdir(home, ".steam");
        Directory.CreateSymbolicLink(Path.Combine(home, ".steam", "steam"), steam);

        var found = Assert.Single(new GameFolders(CreateOptions()).FindDocumentFolders());

        Assert.EndsWith(documents[home.Length..], found.Path);
        Assert.Equal("Steam", found.Name);
    }

    [Fact]
    public void OldLinesDontTakeLevelsAway()
    {
        var book = new CharacterBook(Fakes.GameData, Fakes.Campaign);
        var now = new DateTimeOffset(2026, 12, 20, 18, 0, 0, TimeSpan.Zero);
        book.Apply(new LogEvent(LogEventKind.LevelUp, now, "Smuk", ClassName: "Duelist", Level: 30));
        book.Apply(new LogEvent(LogEventKind.Death, now, "Smuk"));

        book.Apply(new LogEvent(LogEventKind.LevelUp, now.AddDays(-1), "Smuk", ClassName: "Duelist", Level: 12));
        book.Apply(new LogEvent(LogEventKind.Death, now.AddDays(-1), "Smuk"));

        Assert.Equal((30, 1), (book.Current!.Level, book.Current.Deaths));

        // The same name again after the character was deleted.
        book.Apply(new LogEvent(LogEventKind.LevelUp, now.AddDays(1), "Smuk", ClassName: "Witch", Level: 2));
        Assert.Equal((2, "Witch"), (book.Current.Level, book.Current.ClassName!));
    }

    [Fact]
    public async Task GuidesAreSavedCompletely()
    {
        var full = Sample.Guide with
        {
            Id = "https://weird/../id?x=1",
            Name = "Everything",
            Author = "Tester",
            Url = "https://example.com",
            Source = GuideSource.PathOfBuilding,
            Notes = [new GuideNote("Notes", "Line 1\nLine 2 \"ü\"")],
            RewardChoices = [new GuideRewardChoice { RewardId = Fakes.Campaign.Rewards[0].Id, OptionIndex = 1, QuestName = "Quest", RewardText = "Reward" }],
            Warnings = ["Careful"],
            PathOfBuildingCode = "eN",
            Stages =
            [
                Sample.Guide.Stages[1] with
                {
                    MinAct = 4,
                    MaxAct = 6,
                    Notes = [new GuideNote("Stage", "Text")],
                    Passives = [new StagePassive { NodeId = Sample.Nearest[0], WeaponSet = 3, Attribute = GameAttribute.Dexterity, FromLevel = 9, IsPriority = true, Note = "Note" }],
                    OtherTrees = [new StageTree { Name = "Level 20", FromLevel = 20, Passives = [new StagePassive { NodeId = Sample.Nearest[1] }] }],
                    Gear = [new StageItem { Slot = GearSlot.Offhand2, BaseType = "Leather Buckler", Stats = [GearText.ToStat("+50 to maximum Life")], Runes = ["Iron Rune"], FromLevel = 5 }],
                    GearPriority = [GearSlot.Ring1, GearSlot.Belt],
                    Jewels = [new StageJewel { NodeId = 5, BaseType = "Ruby", Stats = [GearText.ToStat("10% increased Damage")] }],
                    SpiritBudget = 160,
                },
            ],
        };
        var library = new BuildLibrary(CreateOptions(), NullLogger<BuildLibrary>.Instance);
        await library.LoadAsync();
        var raised = 0;
        library.Changed += (_, _) => raised++;
        await library.SaveAsync(Sample.Guide);
        await library.SaveAsync(full);

        var next = new BuildLibrary(CreateOptions(), NullLogger<BuildLibrary>.Instance);
        await next.LoadAsync();

        Assert.Equal(2, raised);
        Assert.Equal(2, next.Guides.Count);
        foreach (var id in new[] { Sample.Guide.Id, full.Id }) Assert.Equal(JsonSerializer.Serialize(library.Find(id), BuildJson.Options), JsonSerializer.Serialize(next.Find(id), BuildJson.Options));
        var stage = next.Find(full.Id)!.Stages[0];
        Assert.Equal((3, GameAttribute.Dexterity), (stage.Passives[0].WeaponSet, stage.Passives[0].Attribute!.Value));
        Assert.Equal([GearSlot.Ring1, GearSlot.Belt], stage.GearPriority);
        Assert.Equal(WeaponSets.Set1, stage.Skills[0].WeaponSets);
        Assert.Single(stage.OtherTrees[0].Passives);

        // A strange id must not lead out of the folder.
        Assert.Equal(2, Directory.GetFiles(Path.Combine(Data, "guides")).Length);

        await next.DeleteAsync(Sample.Guide.Id);
        Assert.Null(next.Find(Sample.Guide.Id));
        Assert.Single(next.Guides);
    }

    [Fact]
    public async Task ABrokenFileDoesntStopTheStart()
    {
        Mkdir(Data, "guides");
        File.WriteAllText(Path.Combine(Data, "guides", "broken.json"), "{ half");
        File.WriteAllText(Path.Combine(Data, "characters.json"), "");

        var library = new BuildLibrary(CreateOptions(), NullLogger<BuildLibrary>.Instance);
        await library.LoadAsync();
        using var tracker = CreateTracker();
        var character = await tracker.AddAsync("Smuk", "Knight", 40);

        Assert.Empty(library.Guides);
        Assert.Equal(("Duelist", "Knight", 40), (character.ClassName!, character.Ascendancy!, character.Level));
    }
}
