using SharpHook.Data;

namespace Sidekick.Common.Platform.Linux.Touch;

/// <summary>
/// The keys of the on-screen keyboard for SharpHook, which types when the virtual keyboard isn't available.
/// </summary>
internal static class FallbackKeys
{
    private static readonly Dictionary<ushort, KeyCode> Keys = Create();

    /// <summary>
    /// Gets SharpHook's key for a Linux key code.
    /// </summary>
    public static bool TryGet(ushort keyCode, out KeyCode key) => Keys.TryGetValue(keyCode, out key);

    private static Dictionary<ushort, KeyCode> Create()
    {
        var keys = new Dictionary<ushort, KeyCode>();

        // Linux numbers the keys row by row, from the left to the right of a US keyboard.
        Add(1, KeyCode.VcEscape, KeyCode.Vc1, KeyCode.Vc2, KeyCode.Vc3, KeyCode.Vc4, KeyCode.Vc5, KeyCode.Vc6, KeyCode.Vc7, KeyCode.Vc8, KeyCode.Vc9, KeyCode.Vc0, KeyCode.VcMinus, KeyCode.VcEquals, KeyCode.VcBackspace);
        Add(15, KeyCode.VcTab, KeyCode.VcQ, KeyCode.VcW, KeyCode.VcE, KeyCode.VcR, KeyCode.VcT, KeyCode.VcY, KeyCode.VcU, KeyCode.VcI, KeyCode.VcO, KeyCode.VcP, KeyCode.VcOpenBracket, KeyCode.VcCloseBracket, KeyCode.VcEnter);
        Add(29, KeyCode.VcLeftControl, KeyCode.VcA, KeyCode.VcS, KeyCode.VcD, KeyCode.VcF, KeyCode.VcG, KeyCode.VcH, KeyCode.VcJ, KeyCode.VcK, KeyCode.VcL, KeyCode.VcSemicolon, KeyCode.VcQuote, KeyCode.VcBackQuote);
        Add(42, KeyCode.VcLeftShift, KeyCode.VcBackslash, KeyCode.VcZ, KeyCode.VcX, KeyCode.VcC, KeyCode.VcV, KeyCode.VcB, KeyCode.VcN, KeyCode.VcM, KeyCode.VcComma, KeyCode.VcPeriod, KeyCode.VcSlash);
        Add(56, KeyCode.VcLeftAlt, KeyCode.VcSpace);
        keys[103] = KeyCode.VcUp;
        keys[105] = KeyCode.VcLeft;
        keys[106] = KeyCode.VcRight;
        keys[108] = KeyCode.VcDown;
        return keys;

        void Add(ushort first, params KeyCode[] row)
        {
            for (var i = 0; i < row.Length; i++)
            {
                keys[(ushort)(first + i)] = row[i];
            }
        }
    }
}
