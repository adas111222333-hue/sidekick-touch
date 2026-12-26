namespace Sidekick.Avalonia.Touch;

/// <summary>
/// The rows of keys of the on-screen keyboard.
/// </summary>
public static class TouchKeyboardLayout
{
    /// <summary>
    /// The Linux key code of Shift.
    /// </summary>
    public const ushort ShiftCode = 42;

    /// <summary>
    /// The Linux key code of Ctrl.
    /// </summary>
    public const ushort ControlCode = 29;

    /// <summary>
    /// The Linux key code of A, which selects everything together with Ctrl.
    /// </summary>
    public const ushort SelectAllCode = 30;

    /// <summary>
    /// The Linux key code of V, which pastes together with Ctrl.
    /// </summary>
    public const ushort PasteCode = 47;

    /// <summary>
    /// The Linux key code of Backspace.
    /// </summary>
    public const ushort BackspaceCode = 14;

    /// <summary>
    /// Gets a full keyboard with a number row. The keys are where they are on a US keyboard, since the desktop decides from
    /// their place what they type.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<TouchKey>> Letters { get; } =
    [
        [
            .. Characters(41, "`", "~"), .. Characters(2, "1234567890-=", "!@#$%^&*()_+"),
            new(TouchKeyKind.Action, "⌫", BackspaceCode, Width: 2),
        ],
        [
            new(TouchKeyKind.Action, "Tab", 15, Width: 1.5), .. Characters(16, "qwertyuiop[]", "QWERTYUIOP{}"),
            new(TouchKeyKind.Character, "\\", 43, "|", 1.5),
        ],
        [
            new(TouchKeyKind.Control, "Ctrl", ControlCode, Width: 1.75), .. Characters(30, "asdfghjkl;'", "ASDFGHJKL:\""),
            new(TouchKeyKind.Action, "Enter", 28, Width: 2.25, IsAccent: true),
        ],
        [
            new(TouchKeyKind.Shift, "Shift", ShiftCode, Width: 2.25), .. Characters(44, "zxcvbnm,./", "ZXCVBNM<>?"),
            new(TouchKeyKind.Shift, "Shift", ShiftCode, Width: 2.75),
        ],
        [
            new(TouchKeyKind.Action, "Esc", 1, Width: 1.5), new(TouchKeyKind.Switch, "123", Width: 1.75),
            new(TouchKeyKind.Character, " ", 57, Width: 4.5), new(TouchKeyKind.Paste, "Paste", Width: 1.75),
            new(TouchKeyKind.Action, "←", 105), new(TouchKeyKind.Action, "↑", 103), new(TouchKeyKind.Action, "↓", 108), new(TouchKeyKind.Action, "→", 106),
            new(TouchKeyKind.Close, "Hide", Width: 1.5),
        ],
    ];

    /// <summary>
    /// Gets a small pad for fields that only take a number.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<TouchKey>> Numbers { get; } =
    [
        [.. Characters(8, "789"), new(TouchKeyKind.Action, "⌫", BackspaceCode, Width: 1.3)],
        [.. Characters(5, "456"), new(TouchKeyKind.Clear, "Clear", Width: 1.3)],
        [.. Characters(2, "123"), new(TouchKeyKind.Switch, "ABC", Width: 1.3)],
        [
            new(TouchKeyKind.Character, "-", 12), new(TouchKeyKind.Character, "0", 11), new(TouchKeyKind.Character, ".", 52),
            new(TouchKeyKind.Close, "Done", Width: 1.3, IsAccent: true),
        ],
    ];

    /// <summary>
    /// Gets the name JavaScript has for a key that changes a text field, or null for other keys.
    /// </summary>
    public static string? GetName(ushort code) => code switch
    {
        BackspaceCode => "Backspace",
        28 => "Enter",
        103 => "ArrowUp",
        105 => "ArrowLeft",
        106 => "ArrowRight",
        108 => "ArrowDown",
        _ => null,
    };

    /// <summary>
    /// Neighboring keys, which have consecutive codes.
    /// </summary>
    private static IEnumerable<TouchKey> Characters(ushort first, string labels, string? shiftLabels = null) =>
        labels.Select((label, index) => new TouchKey(TouchKeyKind.Character, label.ToString(), (ushort)(first + index), shiftLabels?[index].ToString()));
}
