namespace Sidekick.Common.Platform;

/// <summary>
/// The hotkeys that don't reach Sidekick, because another program has them. The settings say so next to the key, since nothing else would.
/// </summary>
public sealed class HotkeyConflicts
{
    private volatile string[] taken = [];

    /// <summary>
    /// Raised when that changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Whether another program has a hotkey.
    /// </summary>
    /// <param name="hotkey">The hotkey, like "Alt+G".</param>
    public bool IsTaken(string? hotkey) => hotkey != null && taken.Contains(hotkey);

    /// <summary>
    /// Remembers all hotkeys that are taken.
    /// </summary>
    /// <param name="hotkeys">The hotkeys.</param>
    public void Set(IEnumerable<string> hotkeys)
    {
        var next = hotkeys.Distinct().Order(StringComparer.Ordinal).ToArray();
        if (next.SequenceEqual(taken)) return;

        taken = next;
        Changed?.Invoke();
    }
}
