namespace Sidekick.Avalonia.Touch;

/// <summary>
/// One key of the on-screen keyboard.
/// </summary>
/// <param name="Kind">What the key does.</param>
/// <param name="Label">What is written on it.</param>
/// <param name="Code">The key it presses, as a Linux key code.</param>
/// <param name="ShiftLabel">What is written on it while Shift is on, if that differs.</param>
/// <param name="Width">How wide it is, compared to a letter.</param>
/// <param name="IsAccent">Whether it stands out.</param>
public record TouchKey(TouchKeyKind Kind, string Label, ushort Code = 0, string? ShiftLabel = null, double Width = 1, bool IsAccent = false);
