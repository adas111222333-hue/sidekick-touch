using Sidekick.Common.Platform;

namespace Sidekick.Modules.Items.Keybinds;

/// <summary>
/// Copies the item under the mouse.
/// </summary>
/// <param name="clipboardProvider">Presses the keys of the game and reads what it copied.</param>
/// <param name="touchPlatform">Has a keyboard of its own on Linux.</param>
public sealed class ItemCopier(IClipboardProvider clipboardProvider, ITouchPlatform? touchPlatform = null)
{
    /// <summary>
    /// Copies the item.
    /// </summary>
    /// <returns>Its text, or null when there was none.</returns>
    public async Task<string?> CopyAsync()
    {
        var text = await clipboardProvider.Copy();
        if (text != null || touchPlatform is not { HasVirtualInput: true }) return text;

        // The desktop can refuse the keys, like KDE without its Remote Control permission. Sidekick's own keyboard doesn't need that.
        await touchPlatform.PrepareAsync();
        using (touchPlatform.BeginTouchCopy())
        {
            return await clipboardProvider.Copy();
        }
    }
}
