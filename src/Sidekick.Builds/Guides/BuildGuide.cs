using System.Text.Json.Serialization;

namespace Sidekick.Builds.Guides;

/// <summary>
/// A build guide the player follows, imported from a web page, a file or a code. Stages are in the order they are played.
/// Records are never changed after the import, make a copy with <c>with</c> instead, so they can be read from any thread.
/// </summary>
public sealed record BuildGuide
{
    /// <summary>The newest <see cref="FormatVersion"/>. It goes up when an import reads more than before.</summary>
    public const int CurrentFormatVersion = 2;

    /// <summary>
    /// What the app could read when the guide was imported. Guides are kept as they were read, so an old one lacks what was added since then, like links.
    /// 0 for guides from before this was written down.
    /// </summary>
    public int FormatVersion { get; init; }

    /// <summary>True when importing the guide again shows more of it.</summary>
    [JsonIgnore]
    public bool IsOutdated => FormatVersion < CurrentFormatVersion;

    /// <summary>Stable id, made from the url or the content, so importing the same guide again replaces it.</summary>
    public string Id { get; init; } = "";

    /// <summary>The guide's name.</summary>
    public string Name { get; init; } = "";

    /// <summary>The author, when known.</summary>
    public string? Author { get; init; }

    /// <summary>The page the guide came from, to open it again or to import a newer version.</summary>
    public string? Url { get; init; }

    /// <summary>Where it was imported from.</summary>
    public GuideSource Source { get; init; }

    /// <summary>The class, e.g. "Duelist". Null when the guide doesn't say and it can't be derived.</summary>
    public string? ClassName { get; init; }

    /// <summary>The ascendancy, e.g. "Lich".</summary>
    public string? Ascendancy { get; init; }

    /// <summary>The game version the guide says it is for, e.g. "1.0". Null when unknown.</summary>
    public string? GameVersion { get; init; }

    /// <summary>When it was imported.</summary>
    public DateTimeOffset ImportedAt { get; init; }

    /// <summary>The parts of the guide's text, shortened. Shown to the player as notes.</summary>
    public IReadOnlyList<GuideNote> Notes { get; init; } = [];

    /// <summary>The stages in playing order. Always at least one.</summary>
    public IReadOnlyList<BuildStage> Stages { get; init; } = [];

    /// <summary>What the author picks at the campaign rewards that let you choose.</summary>
    public IReadOnlyList<GuideRewardChoice> RewardChoices { get; init; } = [];

    /// <summary>A Path of Building 2 code that came with the guide, to copy.</summary>
    public string? PathOfBuildingCode { get; init; }

    /// <summary>Things that could not be read, in simple words. The player should know that parts are missing.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>Finds a stage by its id.</summary>
    /// <param name="stageId">The stage id.</param>
    public BuildStage? FindStage(string? stageId) => stageId == null ? null : Stages.FirstOrDefault(x => x.Id == stageId);
}
