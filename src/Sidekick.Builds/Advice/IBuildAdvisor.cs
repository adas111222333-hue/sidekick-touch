using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Works out what a character that follows a guide should do next. Keeps no state and is safe to use from any thread.
/// </summary>
public interface IBuildAdvisor
{
    /// <summary>Works out everything the UI shows.</summary>
    /// <param name="guide">The guide.</param>
    /// <param name="character">The character. For a guide without a character use a new <see cref="CharacterState"/> with a level.</param>
    /// <param name="options">Settings, or null for the default ones.</param>
    BuildAdvice GetAdvice(BuildGuide guide, CharacterState character, AdviceOptions? options = null);

    /// <summary>The stage for a character: the pinned one, else the one that fits its level.</summary>
    /// <param name="guide">The guide.</param>
    /// <param name="character">The character.</param>
    (BuildStage Stage, StageReason Reason) GetStage(BuildGuide guide, CharacterState character);

    /// <summary>Compares two stages.</summary>
    /// <param name="from">The stage before.</param>
    /// <param name="to">The stage after.</param>
    /// <param name="character">The character, to only list passives to give back that it has. Can be null.</param>
    StageChange Compare(BuildStage from, BuildStage to, CharacterState? character = null);

    /// <summary>
    /// Everything a stage wants that comes from drops or shops, in the order to get it: gear with both weapon sets, flasks, charms, jewels, and gems that can't
    /// be cut. For the current stage it is also in <see cref="BuildAdvice.WantedItems"/>.
    /// </summary>
    /// <param name="guide">The guide.</param>
    /// <param name="character">The character, to know what it has already.</param>
    /// <param name="stage">Any stage of the guide, or null for the current one.</param>
    IReadOnlyList<WantedItem> GetWantedItems(BuildGuide guide, CharacterState character, BuildStage? stage = null);

    /// <summary>
    /// How far the character is with every stage of the guide, in the order of the guide. This works out the advice for each one, so don't call it on the thread
    /// of a UI.
    /// </summary>
    /// <param name="guide">The guide.</param>
    /// <param name="character">The character.</param>
    IReadOnlyList<StageOverview> GetStages(BuildGuide guide, CharacterState character);

    /// <summary>What the character needs to go from its stage to another one. As slow as <see cref="GetStages"/> with two stages.</summary>
    /// <param name="guide">The guide.</param>
    /// <param name="character">The character.</param>
    /// <param name="stageId">The other stage.</param>
    /// <returns>The comparison, or null when the guide has no such stage.</returns>
    StageComparison? CompareWith(BuildGuide guide, CharacterState character, string stageId);

    /// <summary>Works out what a slot needs for one choice of the guide. <see cref="BuildAdvice.Needs"/> has it for the first one.</summary>
    /// <param name="advice">The advice.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="wish">The choice, or null.</param>
    GearNeed GetNeed(BuildAdvice advice, GearSlot slot, StageItem? wish);
}
