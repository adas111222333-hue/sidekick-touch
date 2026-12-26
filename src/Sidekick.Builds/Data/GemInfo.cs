using Sidekick.Builds.Models;

namespace Sidekick.Builds.Data;

/// <summary>
/// A gem in the game data.
/// </summary>
public sealed record GemInfo
{
    /// <summary>The id the game uses in .build files, e.g. "Metadata/Items/Gems/SkillGemEarthquake".</summary>
    public string Id { get; init; } = "";

    /// <summary>The name in the game.</summary>
    public string Name { get; init; } = "";

    /// <summary>What kind of gem it is.</summary>
    public GemKind Kind { get; init; }

    /// <summary>Gem tags as shown in the game, e.g. "AoE", "Cold", "Duration".</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>How the attribute requirement is split: 100/0/0 for a pure strength gem, 50/50/0 for a mixed one.</summary>
    public AttributeValues AttributeWeights { get; init; }

    /// <summary>The uncut gem it is made from.</summary>
    public UncutGemKind UncutGem { get; init; }

    /// <summary>
    /// The lowest level of the uncut gem that can be cut into this gem. 0 when it can't be cut, see <see cref="UncutGemKind.None"/>.
    /// </summary>
    public int UncutLevel { get; init; }

    /// <summary>True for lineage supports, which can't be cut and can be used only once.</summary>
    public bool IsLineage => Kind == GemKind.Support && Tags.Contains("Lineage");

    /// <summary>The name the game's data uses for the effect, e.g. "ContagionPlayer". Web sites use it too, in lower case.</summary>
    public string EffectId { get; init; } = "";

    /// <summary>Weapons the skill needs, e.g. "One Hand Mace". Empty when it works with anything.</summary>
    public IReadOnlyList<string> Weapons { get; init; } = [];

    /// <summary>
    /// Spirit it reserves per gem level, index 0 is level 1. A single value when it doesn't change with the level, empty when it uses none.
    /// </summary>
    public IReadOnlyList<int> Spirit { get; init; } = [];

    /// <summary>True when <see cref="Spirit"/> is for a single minion, and the player chooses how many there are.</summary>
    public bool IsSpiritPerMinion { get; init; }

    /// <summary>How much more spirit a support makes the skill cost, in percent. 0 for most.</summary>
    public int ReservationMorePercent { get; init; }

    /// <summary>Supports of the same family can't be in the same skill (e.g. "Rapid Attacks"). Null for skills.</summary>
    public string? Family { get; init; }

    /// <summary>The icon in the game's files without the ending, e.g. "Art/2DArt/SkillIcons/BirthofFury", or null.</summary>
    public string? Art { get; init; }

    /// <summary>What it does, one or two sentences from the game.</summary>
    public string? Description { get; init; }

    /// <summary>Character level needed per gem level, index 0 is gem level 1. Empty for supports without a level.</summary>
    public IReadOnlyList<int> LevelRequirements { get; init; } = [];

    /// <summary>The spirit it reserves at a gem level, 0 when it uses none.</summary>
    /// <param name="gemLevel">The gem level.</param>
    public int GetSpirit(int gemLevel) => Spirit.Count == 0 ? 0 : Spirit[Math.Clamp(gemLevel - 1, 0, Spirit.Count - 1)];
}
