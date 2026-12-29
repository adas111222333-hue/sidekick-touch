namespace Sidekick.Modules.Items.Extras;

/// <summary>
/// What can be done with an item that is worn already.
/// </summary>
public enum ExtraKind
{
    /// <summary>
    /// A rune or a soul core in an empty socket.
    /// </summary>
    Rune = 0,

    /// <summary>
    /// A passive on an amulet.
    /// </summary>
    Anoint = 1,

    /// <summary>
    /// A socket that isn't there yet.
    /// </summary>
    Socket = 2,
}
