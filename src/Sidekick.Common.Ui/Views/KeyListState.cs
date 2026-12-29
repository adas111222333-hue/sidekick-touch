namespace Sidekick.Common.Ui.Views;

/// <summary>
/// Lets a button anywhere on a page open the list of all keys.
/// </summary>
public sealed class KeyListState
{
    /// <summary>
    /// Raised when the list should open.
    /// </summary>
    public event Action? Asked;

    /// <summary>
    /// Opens the list.
    /// </summary>
    public void Open() => Asked?.Invoke();
}
