using Sidekick.Builds.Guides;

namespace Sidekick.Builds;

/// <summary>
/// The guides the player saved, as files in the app's data folder. Safe to use from any thread, the event comes from a background thread.
/// </summary>
public interface IBuildLibrary
{
    /// <summary>Raised after a guide was saved or deleted.</summary>
    event EventHandler? Changed;

    /// <summary>All saved guides, the last imported first.</summary>
    IReadOnlyList<BuildGuide> Guides { get; }

    /// <summary>Loads the saved guides. More calls do nothing.</summary>
    Task LoadAsync();

    /// <summary>Finds a guide by its id.</summary>
    /// <param name="guideId">The guide id.</param>
    BuildGuide? Find(string? guideId);

    /// <summary>Saves a guide. A guide with the same id is replaced.</summary>
    /// <param name="guide">The guide.</param>
    Task SaveAsync(BuildGuide guide);

    /// <summary>Deletes a guide.</summary>
    /// <param name="guideId">The guide id.</param>
    Task DeleteAsync(string guideId);
}
