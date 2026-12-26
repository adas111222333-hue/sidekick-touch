using Sidekick.Common.Ui.Views;

namespace Sidekick.Common.Ui.Touch;

/// <summary>
/// A page with a text field the on-screen keyboard can type in.
/// </summary>
public interface ITouchPage
{
    /// <summary>
    /// Gets the window the page is in.
    /// </summary>
    SidekickViewType View { get; }

    /// <summary>
    /// Types in the field the user is in.
    /// </summary>
    /// <param name="input">What to type or do.</param>
    void Type(TouchInput input);
}
