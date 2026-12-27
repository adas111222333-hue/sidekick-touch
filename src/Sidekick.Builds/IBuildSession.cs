using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds;

/// <summary>
/// The guide that is followed right now by the character that is played right now. It joins the library, the tracker and the advisors, so a UI only
/// needs this service: show <see cref="Advice"/> and draw again on <see cref="Changed"/>.
/// Safe to use from any thread. The event comes from a background thread, so switch to the UI thread first.
/// </summary>
public interface IBuildSession
{
    /// <summary>Raised after <see cref="Advice"/> changed. Several changes at once raise it once.</summary>
    event EventHandler? Changed;

    /// <summary>The followed guide, or null.</summary>
    BuildGuide? Guide { get; }

    /// <summary>
    /// The played character. When none is known yet it is a stand-in at level 1 without a name, so a guide can be read before the game was started.
    /// </summary>
    CharacterState Character { get; }

    /// <summary>The advice for the guide and the character, or null without a guide.</summary>
    BuildAdvice? Advice { get; }

    /// <summary>Why <see cref="Advice"/> is missing or for another stage than the pinned one, in a sentence for the player. Null when all is fine.</summary>
    string? Problem { get; }

    /// <summary>Settings for the advice. Setting it works the advice out again.</summary>
    AdviceOptions Options { get; set; }

    /// <summary>Loads the saved guides and characters and starts to follow the game's log. Call it once at the start, more calls do nothing.</summary>
    /// <param name="cancellationToken">Cancels the start.</param>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>Saves a guide and follows it with the current character.</summary>
    /// <param name="guide">The guide, e.g. from an import.</param>
    Task FollowAsync(BuildGuide guide);

    /// <summary>Follows a saved guide with the current character, or none.</summary>
    /// <param name="guideId">The guide id, or null to stop.</param>
    Task FollowAsync(string? guideId);

    /// <summary>Pins a stage by hand, or goes back to choosing it by level.</summary>
    /// <param name="stageId">The stage id, or null.</param>
    Task PinStageAsync(string? stageId);

    /// <summary>Ticks or unticks a step. It also remembers what the step was about: the gem, the passives or the campaign reward.</summary>
    /// <param name="step">The step.</param>
    /// <param name="isDone">True when it is done.</param>
    Task TickAsync(NextStep step, bool isDone);

    /// <summary>Ticks a skill of the build, or one of its supports, without a step for it.</summary>
    /// <param name="skill">The skill.</param>
    /// <param name="support">The support in the skill, or null for the skill itself.</param>
    /// <param name="isDone">Whether the character has it.</param>
    Task TickGemAsync(SkillAdvice skill, SupportAdvice? support, bool isDone);

    /// <summary>Ticks a skill of the build together with all its supports that can be used by now.</summary>
    /// <param name="skill">The skill.</param>
    /// <param name="isDone">Whether the character has them.</param>
    Task TickSkillAsync(SkillAdvice skill, bool isDone);

    /// <summary>Ticks that skills are bound to their weapon set in the game.</summary>
    /// <param name="skills">The skills with their weapon set.</param>
    /// <param name="isDone">Whether they are bound like that.</param>
    Task TickSkillSetsAsync(IReadOnlyList<SkillSet> skills, bool isDone);

    /// <summary>Changes several passives of the character at once.</summary>
    /// <param name="passives">The numbers of the passives with their weapon set, 0 for all sets.</param>
    /// <param name="isTaken">Whether the character has them.</param>
    Task TickPassivesAsync(IReadOnlyList<(int NodeId, int WeaponSet)> passives, bool isTaken);

    /// <summary>What was ticked last, or null when nothing can be taken back.</summary>
    UndoableTick? LastTick { get; }

    /// <summary>Takes the last tick back.</summary>
    Task UndoAsync();

    /// <summary>Says what a copied item is worth for the build. Null without a guide.</summary>
    /// <param name="itemText">The text copied in the game.</param>
    ItemVerdict? Evaluate(string? itemText);

    /// <summary>Remembers a copied item as worn.</summary>
    /// <param name="itemText">The text copied in the game.</param>
    /// <param name="slot">The slot, or null for the best or only one.</param>
    /// <returns>The slot it was put in, or null when the text is not an item that can be worn.</returns>
    Task<GearSlot?> EquipAsync(string itemText, GearSlot? slot = null);
}
