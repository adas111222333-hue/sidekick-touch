using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Sidekick.Builds.Data;
using Sidekick.Builds.Games;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Planner;
using Xunit;

namespace Sidekick.Builds.Tests;

public sealed class PlannerTests : IDisposable
{
    private readonly string home = Directory.CreateTempSubdirectory("sidekick-planner").FullName;

    private readonly GamePlanner planner;

    public PlannerTests()
    {
        var options = new BuildsOptions
        {
            DataFolder = Path.Combine(home, "data"),
            HomeFolder = home,
        };
        planner = new GamePlanner(new BuildGameData(), new GameFolders(options), NullLogger<GamePlanner>.Instance);
    }

    private string GameFolder => Path.Combine(home, ".local/share/Steam/steamapps/compatdata/2694490/pfx/drive_c/users/steamuser/Documents/My Games/Path of Exile 2");

    private string PlannerFolder => Path.Combine(GameFolder, "BuildPlanner");

    [Fact]
    public async Task WritesAFileForEachStage()
    {
        Directory.CreateDirectory(GameFolder);

        var result = await planner.WriteAsync(ItemAdvisorTests.CreateGuide());

        Assert.True(result.IsSuccess);

        // Windows doesn't allow the colon in the guide's name.
        Assert.Equal(["1 - Act 2 - Lightning Arrow Deadeye.build", "2 - Endgame - Lightning Arrow Deadeye.build"], Directory.GetFiles(PlannerFolder).Select(Path.GetFileName).Order());
    }

    [Fact]
    public async Task ReplacesOnlyItsOwnFiles()
    {
        Directory.CreateDirectory(PlannerFolder);
        var foreign = Path.Combine(PlannerFolder, "Titan.build");
        await File.WriteAllTextAsync(foreign, """{ "name": "Titan", "description": "By someone else" }""");
        var guide = ItemAdvisorTests.CreateGuide();
        await planner.WriteAsync(guide);

        await planner.WriteAsync(guide with { Name = "Other", Stages = [guide.Stages[0]] });
        Assert.Equal(["Other.build", "Titan.build"], Directory.GetFiles(PlannerFolder).Select(Path.GetFileName).Order());

        await planner.RemoveAsync();
        Assert.Equal([foreign], Directory.GetFiles(PlannerFolder));
    }

    [Fact]
    public async Task SaysWhenThereIsNoGame()
    {
        var result = await planner.WriteAsync(ItemAdvisorTests.CreateGuide());

        Assert.False(result.IsSuccess);
        Assert.Empty(result.Files);
    }

    [Fact]
    public void UsesTheNamesOfTheGame()
    {
        var guide = ItemAdvisorTests.CreateGuide();
        var node = new BuildGameData().FindPassive("strength89")!;
        var stage = guide.Stages[0] with
        {
            Passives = [new StagePassive { NodeId = node.Id, WeaponSet = 2, FromLevel = 12 }],
        };

        using var file = JsonDocument.Parse(planner.CreateFile(guide, stage));
        var root = file.RootElement;
        Assert.Equal("Ranger1", root.GetProperty("ascendancy").GetString());

        var passive = root.GetProperty("passives")[0];
        Assert.Equal("strength89", passive.GetProperty("id").GetString());
        Assert.Equal(2, passive.GetProperty("weapon_set").GetInt32());
        Assert.Equal("[12,100]", JsonSerializer.Serialize(passive.GetProperty("level_interval")));

        // Brackets have a meaning in the game's texts, so those of the author must not get there.
        var skill = root.GetProperty("skills")[0];
        Assert.Equal("Weapon set I\nShoot from far away", skill.GetProperty("additional_text").GetString());
        Assert.StartsWith("Metadata/Items/", skill.GetProperty("support_skills")[0].GetProperty("id").GetString());

        Assert.Equal(["Weapon1", "Weapon2", "Ring1"], root.GetProperty("inventory_slots").EnumerateArray().Select(x => x.GetProperty("inventory_id").GetString()));
    }

    public void Dispose() => Directory.Delete(home, recursive: true);
}
