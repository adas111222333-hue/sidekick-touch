using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// The last full set as it is kept in a file: what it is for, everything that was found, and what was picked.
/// </summary>
public sealed record SetFile
{
    /// <summary>
    /// What the items were looked for. Null in files of older versions, where it was for exactly the level and the money below.
    /// </summary>
    public SetSubject? FoundFor { get; init; }

    /// <summary>
    /// The guide.
    /// </summary>
    public required string GuideId { get; init; }

    /// <summary>
    /// The league. The items of other leagues can't be bought.
    /// </summary>
    public string? League { get; init; }

    /// <summary>
    /// The stage the player chose, or null for the one that fits the level.
    /// </summary>
    public string? StageId { get; init; }

    /// <summary>
    /// The level that wears it.
    /// </summary>
    public int Level { get; init; }

    /// <summary>
    /// The money in Exalted Orbs when it was looked for.
    /// </summary>
    public double Budget { get; init; }

    /// <summary>
    /// The money as the player typed it in.
    /// </summary>
    public decimal? Money { get; init; }

    /// <summary>
    /// The currency of the money.
    /// </summary>
    public string? Currency { get; init; }

    /// <summary>
    /// What it is made for.
    /// </summary>
    public SetGoal Goal { get; init; }

    /// <summary>
    /// The skill whose damage counts, or null for the strongest one.
    /// </summary>
    public string? MainSkill { get; init; }

    /// <summary>
    /// The skill of the other weapon set, empty for none, or null for the best one.
    /// </summary>
    public string? OtherSkill { get; init; }

    /// <summary>
    /// Whether it may use what the player has already.
    /// </summary>
    public bool IsUsingOwnGear { get; init; }

    /// <summary>
    /// Gets a value indicating whether the player wanted the passives and gems of the guide instead of those of the own character.
    /// </summary>
    public bool IsForGuide { get; init; }

    /// <summary>
    /// How much item rarity is wanted.
    /// </summary>
    public SetRarity Rarity { get; init; }

    /// <summary>
    /// Whether it leaves out uniques that the guide doesn't name. This way round, older files mean the same as before.
    /// </summary>
    public bool IsWithoutUniques { get; init; }

    /// <summary>
    /// Uniques that no calculation can judge.
    /// </summary>
    public IReadOnlyList<ChaseUnique> Chase { get; init; } = [];

    /// <summary>
    /// All items, each of them once.
    /// </summary>
    public IReadOnlyList<SetFileItem> Items { get; init; } = [];

    /// <summary>
    /// The ids of what was found, by what was looked for.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Found { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>
    /// What has to be looked for again.
    /// </summary>
    public IReadOnlyList<string> Outdated { get; init; } = [];

    /// <summary>
    /// What was searched again for more resistances.
    /// </summary>
    public IReadOnlyList<string> SearchedAgain { get; init; } = [];

    /// <summary>
    /// The ids of the items the player chose.
    /// </summary>
    public IReadOnlyDictionary<GearSlot, string> Pins { get; init; } = new Dictionary<GearSlot, string>();

    /// <summary>
    /// The ids of the items somebody else bought.
    /// </summary>
    public IReadOnlyList<string> Gone { get; init; } = [];

    /// <summary>
    /// The ids of the items the player bought, only in files of older versions.
    /// </summary>
    public IReadOnlyList<string> Bought { get; init; } = [];

    /// <summary>
    /// What the player bought, by the slot it is for.
    /// </summary>
    public IReadOnlyDictionary<GearSlot, SetBought> BoughtItems { get; init; } = new Dictionary<GearSlot, SetBought>();

    /// <summary>
    /// The uniques of the guide that cost too much.
    /// </summary>
    public IReadOnlyDictionary<GearSlot, string> TooExpensive { get; init; } = new Dictionary<GearSlot, string>();

    /// <summary>
    /// What was picked, or null when it didn't get that far.
    /// </summary>
    public SetFilePick? Pick { get; init; }
}
