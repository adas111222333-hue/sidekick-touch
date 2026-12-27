namespace Sidekick.Common.Platform;

/// <summary>
/// Types a text into the game for the player: into its search box, or into the chat. Only the desktop app with a touch button can do this, so pages
/// ask for it optionally. Each call is one tap of the player and at most one message, as the rules of the game want it.
/// </summary>
public interface IGameTyper
{
    /// <summary>
    /// Puts a text into the search box of the stash or vendor that is open in the game.
    /// </summary>
    /// <param name="text">The text. It is in the clipboard afterwards when the game can't be reached.</param>
    /// <returns>False when the game isn't there to type in.</returns>
    Task<bool> SearchAsync(string text);

    /// <summary>
    /// Writes a message or a command into the chat of the game.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="isSent">Whether it is sent, or left there for the player to finish.</param>
    /// <returns>False when the game isn't there to type in.</returns>
    Task<bool> ChatAsync(string message, bool isSent);
}
