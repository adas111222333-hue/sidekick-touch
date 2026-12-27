using System.Text.Json.Serialization;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Guides;

/// <summary>
/// One stage (variant) of a guide, e.g. "Act 1" or "Endgame", with everything the character should have in it.
/// </summary>
public sealed record BuildStage
{
    /// <summary>Id that is unique in the guide and stays the same when the guide is imported again.</summary>
    public string Id { get; init; } = "";

    /// <summary>The name the author gave it.</summary>
    public string Name { get; init; } = "";

    /// <summary>What part of the game it is for.</summary>
    public StageKind Kind { get; init; }

    /// <summary>First character level of the stage. Always set after an import, see <see cref="LevelsAreGuessed"/>.</summary>
    public int MinLevel { get; init; } = 1;

    /// <summary>Last character level of the stage, 100 for the last one.</summary>
    public int MaxLevel { get; init; } = 100;

    /// <summary>True when the guide gives no levels or acts for this stage, so the range is only a guess. The player can pin a stage instead.</summary>
    public bool LevelsAreGuessed { get; init; }

    /// <summary>
    /// True for a stage such as "Overkill" or "Expensive", which comes after the last step for those who have everything already. It is never chosen by
    /// level, only by hand.
    /// </summary>
    public bool IsOptional { get; init; }

    /// <summary>First act of the stage when its name has one, else null.</summary>
    public int? MinAct { get; init; }

    /// <summary>Last act of the stage when its name has one, else null.</summary>
    public int? MaxAct { get; init; }

    /// <summary>The author's text about this stage.</summary>
    public IReadOnlyList<GuideNote> Notes { get; init; } = [];

    /// <summary>The skills in the author's order, the most important first when the guide gives an order.</summary>
    public IReadOnlyList<StageSkill> Skills { get; init; } = [];

    /// <summary>The gems in the order the author says to level or get them. Empty when the guide has no such list.</summary>
    public IReadOnlyList<PriorityGem> GemPriority { get; init; } = [];

    /// <summary>Passives of the main tree and the weapon sets, in the order to take them. See <see cref="PassiveOrderIsGuessed"/>.</summary>
    public IReadOnlyList<StagePassive> Passives { get; init; } = [];

    /// <summary>True when the guide gives no order, so it was made from the shape of the tree.</summary>
    public bool PassiveOrderIsGuessed { get; init; }

    /// <summary>Ascendancy passives, in the order to take them.</summary>
    public IReadOnlyList<StagePassive> AscendancyPassives { get; init; } = [];

    /// <summary>More passive trees the author shows for this stage, e.g. steps while leveling. Empty for most guides.</summary>
    public IReadOnlyList<StageTree> OtherTrees { get; init; } = [];

    /// <summary>Gear per slot, with each weapon set as its own slot. A slot can be listed more than once when the guide has alternatives.</summary>
    public IReadOnlyList<StageItem> Gear { get; init; } = [];

    /// <summary>Gear slots or items in the order the author says to get them. Empty when the guide has no order.</summary>
    public IReadOnlyList<GearSlot> GearPriority { get; init; } = [];

    /// <summary>Jewels in the passive tree.</summary>
    public IReadOnlyList<StageJewel> Jewels { get; init; } = [];

    /// <summary>The spirit the author expects to have, when the guide says so.</summary>
    public int? SpiritBudget { get; init; }

    /// <summary>"Level 1-23", for a label. Stages that aren't chosen by level say so.</summary>
    [JsonIgnore]
    public string LevelText => IsOptional ? "Nice to have" : MinLevel >= MaxLevel ? $"Level {MinLevel}" : MaxLevel >= 100 ? $"Level {MinLevel}+" : $"Level {MinLevel}-{MaxLevel}";

    /// <summary>All wanted items for a slot, the author's first choice first.</summary>
    /// <param name="slot">The slot.</param>
    public IEnumerable<StageItem> GetGear(GearSlot slot) => Gear.Where(x => x.Slot == slot);
}
