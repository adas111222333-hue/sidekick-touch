namespace Sidekick.Common.Ui.Touch;

/// <summary>
/// Something the on-screen keyboard does in a text field.
/// </summary>
/// <param name="Action">"text" to type, or the name of a key as JavaScript calls it: "Backspace", "Enter" or an arrow. "Clear"
/// empties the field, "Done" leaves it.</param>
/// <param name="Text">What to type.</param>
public record TouchInput(string Action, string? Text = null);
