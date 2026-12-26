using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Planner;

/// <summary>
/// Gives a guide to the game's own Build Planner, which then marks its passives, gems and gear in the game. Each stage is a .build file.
/// The game notices new files on its own. Only files made by this app are ever changed or deleted.
/// </summary>
public interface IGamePlanner
{
    /// <summary>All folders where a game on this computer looks for .build files. They may not exist yet, but the game's folder around them does.</summary>
    IReadOnlyList<PlannerFolder> FindFolders();

    /// <summary>The .build file of a stage as text, to save or share.</summary>
    /// <param name="guide">The guide.</param>
    /// <param name="stage">The stage.</param>
    string CreateFile(BuildGuide guide, BuildStage stage);

    /// <summary>
    /// Writes all stages of a guide, sorted by their names ("1 - Act 1 - Name"), and removes the files of guides written before.
    /// </summary>
    /// <param name="guide">The guide.</param>
    /// <param name="folder">The folder, or null for all folders found.</param>
    /// <param name="cancellationToken">Cancels writing.</param>
    Task<PlannerResult> WriteAsync(BuildGuide guide, string? folder = null, CancellationToken cancellationToken = default);

    /// <summary>Removes all files made by this app.</summary>
    /// <param name="folder">The folder, or null for all folders found.</param>
    /// <param name="cancellationToken">Cancels removing.</param>
    Task<PlannerResult> RemoveAsync(string? folder = null, CancellationToken cancellationToken = default);

    /// <summary>The files made by this app that are in the folders now.</summary>
    /// <param name="folder">The folder, or null for all folders found.</param>
    IReadOnlyList<string> GetWrittenFiles(string? folder = null);
}
