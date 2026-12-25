namespace Sidekick.Common.Ui.Touch;

/// <summary>
/// A text field the user tapped, so the keyboard can open without covering it.
/// </summary>
/// <param name="IsNumeric">Whether the field only takes a number.</param>
/// <param name="Left">Where the field starts, from 0 (left) to 1 (right) of the page.</param>
/// <param name="Top">Where the field starts, from 0 (top) to 1 (bottom) of the page.</param>
/// <param name="Right">Where the field ends, from 0 (left) to 1 (right) of the page.</param>
/// <param name="Bottom">Where the field ends, from 0 (top) to 1 (bottom) of the page.</param>
public record TouchField(bool IsNumeric, double Left, double Top, double Right, double Bottom);
