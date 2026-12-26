using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;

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

    /// <summary>All passives of a stage to draw as a whole, e.g. for a full screen view of the tree.</summary>
    /// <param name="guide">The guide.</param>
    /// <param name="stage">The stage, can be another one than the current.</param>
    /// <param name="character">The character.</param>
    PassiveGraph GetFullGraph(BuildGuide guide, BuildStage stage, CharacterState character);
}
