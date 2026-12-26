using System.Text.Json;
using Microsoft.Extensions.Logging;
using Sidekick.Builds.Data;
using Sidekick.Builds.Games;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;
using Sidekick.Builds.Storage;

namespace Sidekick.Builds.Planner;

/// <summary>
/// Writes guides into the folder of the game's build planner.
/// </summary>
internal sealed class GamePlanner(IBuildGameData gameData, GameFolders folders, ILogger<GamePlanner> logger) : IGamePlanner
{
    private const string FolderName = "BuildPlanner";

    private const string Extension = ".build";

    /// <summary>
    /// Ends the description of every file made here. It tells them apart from files the player downloaded, which are never touched.
    /// </summary>
    private const string Mark = "(from Sidekick Touch)";

    /// <summary>Wine and Windows allow 255 signs for a file, the rest is for the number and the stage.</summary>
    private const int MaximumNameLength = 80;

    private const int MaximumLevel = 100;

    private static readonly JsonSerializerOptions Options = new(BuildJson.Options)
    {
        WriteIndented = true,
    };

    /// <inheritdoc/>
    public IReadOnlyList<PlannerFolder> FindFolders() => folders.FindDocumentFolders()
        .Select(x => (Path: Path.Combine(x.Path, FolderName), x.Name))
        .Select(x => new PlannerFolder(x.Path, x.Name, Directory.Exists(x.Path)))
        .ToList();

    /// <inheritdoc/>
    public string CreateFile(BuildGuide guide, BuildStage stage)
    {
        var file = new PlannerFile
        {
            Name = GetName(guide, stage),
            Author = guide.Author,
            Description = $"{stage.LevelText}. {guide.Url} {Mark}".Replace("  ", " "),
            Ascendancy = gameData.FindAscendancy(guide.Ascendancy)?.Id,
            Passives = stage.Passives.Concat(stage.AscendancyPassives).Select(x => CreatePassive(x, stage)).OfType<PlannerPassive>().DistinctBy(x => x.Id).ToList(),
            Skills = stage.Skills.Select(x => CreateSkill(x, stage)).OfType<PlannerSkill>().ToList(),
            Slots = stage.Gear.GroupBy(x => x.Slot).OrderBy(x => x.Key).Select(x => CreateSlot(x.Key, x.ToList())).ToList(),
        };

        return JsonSerializer.Serialize(file, Options);
    }

    /// <inheritdoc/>
    public Task<PlannerResult> WriteAsync(BuildGuide guide, string? folder = null, CancellationToken cancellationToken = default) => Task.Run(async () =>
    {
        var targets = GetFolders(folder);
        if (targets.Count == 0) return new PlannerResult(false, "Path of Exile 2 wasn't found here. Start it once, then try again.", []);

        // The same name twice would be one file, e.g. for two guides "Endgame" of the same build.
        var files = guide.Stages.Select(x => (Name: GetFileName(guide, x), Content: CreateFile(guide, x))).DistinctBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var written = new List<string>();
        foreach (var target in targets)
        {
            try
            {
                Directory.CreateDirectory(target);
                var old = GetWrittenFiles(target).ToHashSet(StringComparer.Ordinal);
                foreach (var (name, content) in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var path = Path.Combine(target, name);
                    old.Remove(path);

                    // The game watches the folder, so a file that is still the same is left alone. It is written in place, not
                    // moved here, because that is what the game sees when a player saves one there.
                    if (!File.Exists(path) || await File.ReadAllTextAsync(path, cancellationToken) != content) await File.WriteAllTextAsync(path, content, cancellationToken);

                    written.Add(path);
                }

                foreach (var path in old) File.Delete(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(e, "[Builds] Could not write into the game's build planner.");
            }
        }

        return written.Count == 0
            ? new PlannerResult(false, "The game's build planner folder can't be written to.", [])
            : new PlannerResult(true, files.Count == 1 ? "The build is in the game's build planner now." : $"All {files.Count} stages are in the game's build planner now.", written);
    }, cancellationToken);

    /// <inheritdoc/>
    public Task<PlannerResult> RemoveAsync(string? folder = null, CancellationToken cancellationToken = default) => Task.Run(() =>
    {
        var removed = new List<string>();
        foreach (var path in GetWrittenFiles(folder))
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                File.Delete(path);
                removed.Add(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(e, "[Builds] Could not remove a file from the game's build planner.");
            }
        }

        return new PlannerResult(true, removed.Count == 0 ? "There was nothing of mine in the game." : "Removed from the game.", removed);
    }, cancellationToken);

    /// <inheritdoc/>
    public IReadOnlyList<string> GetWrittenFiles(string? folder = null) => GetFolders(folder).Where(Directory.Exists).SelectMany(x => Directory.EnumerateFiles(x, "*" + Extension)).Where(IsMine).ToList();

    private static string GetName(BuildGuide guide, BuildStage stage)
    {
        if (guide.Stages.Count < 2) return guide.Name;

        // The game sorts its list by name, so the number keeps the stages in order.
        var number = guide.Stages.ToList().FindIndex(x => x.Id == stage.Id) + 1;
        return $"{number.ToString(guide.Stages.Count > 9 ? "00" : "0")} - {stage.Name} - {guide.Name}";
    }

    private static string GetFileName(BuildGuide guide, BuildStage stage)
    {
        // These are the signs Windows doesn't allow. The game thinks it runs there, so they also matter on Linux.
        var name = string.Concat(GetName(guide, stage).Select(x => char.IsControl(x) || "\\/:*?\"<>|".Contains(x) ? ' ' : x));
        name = string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return (name.Length > MaximumNameLength ? name[..MaximumNameLength] : name).TrimEnd('.', ' ', '-') + Extension;
    }

    private IReadOnlyList<string> GetFolders(string? folder) => folder != null ? [folder] : FindFolders().Select(x => x.Path).ToList();

    private bool IsMine(string path)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(path));
            return document.RootElement.ValueKind == JsonValueKind.Object
                   && document.RootElement.TryGetProperty("description", out var description)
                   && description.ValueKind == JsonValueKind.String
                   && description.GetString()!.EndsWith(Mark, StringComparison.Ordinal);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private PlannerPassive? CreatePassive(StagePassive passive, BuildStage stage)
    {
        if (gameData.FindPassive(passive.NodeId) is not { Kind: not (PassiveKind.ClassStart or PassiveKind.AscendancyStart) } node) return null;

        var hints = new[]
        {
            passive.Attribute is { } attribute ? $"Pick {attribute}" : null,
            passive.WeaponSet == 3 ? "Weapon set III" : null,
            PlannerText.Shorten(passive.Note),
        };
        return new PlannerPassive
        {
            Id = node.StringId,
            WeaponSet = passive.WeaponSet is 1 or 2 ? passive.WeaponSet : null,
            Levels = GetLevels(passive.FromLevel, null, stage),
            Text = hints.Any(x => x != null) ? string.Join('\n', hints.Where(x => x != null)) : null,
        };
    }

    private static PlannerSkill? CreateSkill(StageSkill skill, BuildStage stage)
    {
        if (skill.GemId == null) return null;

        var supports = skill.Supports.Where(x => x.GemId != null).Select(x => new PlannerSkill
        {
            Id = x.GemId!,
            Levels = GetLevels(x.FromLevel, null, stage),
            Text = PlannerText.Shorten(x.Note),
        }).ToList();
        var sets = skill.WeaponSets switch
        {
            WeaponSets.Set1 => "Weapon set I",
            WeaponSets.Set2 => "Weapon set II",
            WeaponSets.Set3 => "Weapon set III",
            _ => null,
        };
        var note = PlannerText.Shorten(skill.Note);
        return new PlannerSkill
        {
            Id = skill.GemId,
            Levels = GetLevels(skill.FromLevel, skill.ToLevel, stage),
            Text = sets != null && note != null ? $"{sets}\n{note}" : sets ?? note,
            Supports = supports.Count > 0 ? supports : null,
        };
    }

    private static PlannerSlot CreateSlot(GearSlot slot, IReadOnlyList<StageItem> items)
    {
        // The game shows the name of the unique in large letters, so it only gets the first choice.
        var (id, x) = GetInventory(slot);
        return new PlannerSlot
        {
            Id = id,
            X = x,
            UniqueName = items[0].UniqueName,
            Text = PlannerText.ForItems(items),
        };
    }

    private static (string Id, int X) GetInventory(GearSlot slot) => slot switch
    {
        GearSlot.Helmet => ("Helm1", 0),
        GearSlot.BodyArmour => ("BodyArmour1", 0),
        GearSlot.Gloves => ("Gloves1", 0),
        GearSlot.Boots => ("Boots1", 0),
        GearSlot.Amulet => ("Amulet1", 0),
        GearSlot.Belt => ("Belt1", 0),
        GearSlot.LifeFlask => ("Flask1", 0),
        GearSlot.ManaFlask => ("Flask1", 1),
        GearSlot.Charm1 => ("Flask1", 2),
        GearSlot.Charm2 => ("Flask1", 3),
        GearSlot.Charm3 => ("Flask1", 4),
        _ => (slot.ToString(), 0),
    };

    /// <summary>
    /// The levels something is for, when that isn't the whole stage. The start of the stage is left out on purpose: a player who picks a later stage in the
    /// game wants to see what is in it.
    /// </summary>
    private static IReadOnlyList<int>? GetLevels(int? from, int? to, BuildStage stage)
    {
        var first = from > stage.MinLevel ? from.Value : 1;
        var last = to < stage.MaxLevel ? to.Value : MaximumLevel;
        return first > 1 || last < MaximumLevel ? [first, last] : null;
    }
}
