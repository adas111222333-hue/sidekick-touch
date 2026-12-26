namespace Sidekick.Modules.Builds.Characters;

/// <summary>
/// Makes room on the screen when the player has something to do in another program, and comes back afterwards. Only the desktop app
/// can do this.
/// </summary>
public interface IPlayerScreen
{
    /// <summary>
    /// Closes the page above the game and minimizes the game, so that the next window that opens can be seen.
    /// </summary>
    Task MakeRoomAsync();

    /// <summary>
    /// Shows a page above everything else, when it was above the game before. A page in a regular window stays where it is.
    /// </summary>
    /// <param name="page">The address of the page.</param>
    void ComeBack(string page);
}
