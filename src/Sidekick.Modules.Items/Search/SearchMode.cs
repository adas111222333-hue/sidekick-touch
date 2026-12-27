namespace Sidekick.Modules.Items.Search;

/// <summary>
/// How the choices of a section belong together.
/// </summary>
public enum SearchMode
{
    /// <summary>
    /// The item has to be one of them, like boots or gloves.
    /// </summary>
    OneOf,

    /// <summary>
    /// The player decides whether one of them is enough. Counts together with the other sections of this kind.
    /// </summary>
    AnyOrAll,

    /// <summary>
    /// The item needs each of them.
    /// </summary>
    All,

    /// <summary>
    /// The item must not have any of them.
    /// </summary>
    None,
}
