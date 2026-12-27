using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Items;

/// <summary>
/// Judges items the player copies in the game. Keeps no state and is safe to use from any thread.
/// </summary>
public interface IItemAdvisor
{
    /// <summary>Reads an item text, or returns null when it isn't one.</summary>
    /// <param name="itemText">The text copied in the game.</param>
    CopiedItem? Parse(string? itemText);

    /// <summary>Says what an item is worth for the character's stage of the guide.</summary>
    /// <param name="itemText">The text copied in the game.</param>
    /// <param name="guide">The guide.</param>
    /// <param name="character">The character, for the worn items, the level and the pinned stage.</param>
    /// <param name="stage">The stage to compare with, or null for the current one.</param>
    /// <param name="needs">What the build stops working without, from <see cref="BuildAdvice.Needs"/>, or null to leave that out.</param>
    ItemVerdict Evaluate(string? itemText, BuildGuide guide, CharacterState character, BuildStage? stage = null, IReadOnlyDictionary<GearSlot, GearNeed>? needs = null);

    /// <summary>Looks for stats on an item, however the guide writes them.</summary>
    /// <param name="wanted">The stats.</param>
    /// <param name="item">The item.</param>
    IReadOnlyList<StatMatch> FindStats(IReadOnlyList<WantedStat> wanted, CopiedItem item);

    /// <summary>The slots an item can go in, the most likely first. Empty when it can't be worn.</summary>
    /// <param name="item">The item.</param>
    /// <param name="character">The character. Weapon set 3 and the third ring are only listed when it uses them. Can be null.</param>
    IReadOnlyList<GearSlot> GetSlots(CopiedItem item, CharacterState? character = null);
}
