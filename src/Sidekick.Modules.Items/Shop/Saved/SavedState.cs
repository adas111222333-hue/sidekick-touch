namespace Sidekick.Modules.Items.Shop.Saved;

/// <summary>
/// What the last look at a saved thing said.
/// </summary>
public enum SavedState
{
    /// <summary>
    /// It wasn't checked since it was saved.
    /// </summary>
    New,

    /// <summary>
    /// It costs about the same.
    /// </summary>
    Same,

    /// <summary>
    /// It costs less than when it was saved.
    /// </summary>
    Cheaper,

    /// <summary>
    /// It costs more than when it was saved.
    /// </summary>
    Dearer,

    /// <summary>
    /// It isn't on sale any more.
    /// </summary>
    Gone,
}
