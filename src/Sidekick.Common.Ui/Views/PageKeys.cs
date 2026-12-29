using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;

namespace Sidekick.Common.Ui.Views;

/// <summary>
/// The keys inside the windows of Sidekick: 1 to 5 for the menu, Q and E for the tabs, Esc to go back. They come from the keyboard hook and not from the
/// browser, since a page only hears about keys while the mouse is over it, or after a click into it.
/// </summary>
/// <param name="serviceProvider">Has the hook only where there is one.</param>
/// <param name="viewLocator">Knows which window has the focus.</param>
/// <param name="settingsService">Knows whether Esc closes the window.</param>
/// <param name="logger">The logger.</param>
public sealed class PageKeys(IServiceProvider serviceProvider, IViewLocator viewLocator, ISettingsService settingsService, ILogger<PageKeys> logger)
{
    /// <summary>
    /// How long a page may take to say what it did with Esc. A page that hangs must not keep its window open.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(600);

    private const string Escape = "Esc";

    private readonly Lock gate = new();

    private readonly Dictionary<SidekickViewType, Func<string, Task<bool>>> pages = [];

    private IInputProvider? input;

    /// <summary>
    /// Hands the keys of a window to its page.
    /// </summary>
    /// <param name="type">The window.</param>
    /// <param name="press">Does what a key says. Returns false when the page had nothing to do for it.</param>
    public void Register(SidekickViewType type, Func<string, Task<bool>> press)
    {
        lock (gate)
        {
            pages[type] = press;
            if (input != null || (input = serviceProvider.GetService<IInputProvider>()) == null) return;

            input.OnKeyDown += OnKeyDown;
        }
    }

    /// <summary>
    /// Forgets a page that is gone.
    /// </summary>
    /// <param name="type">The window.</param>
    /// <param name="press">What it was registered with.</param>
    public void Unregister(SidekickViewType type, Func<string, Task<bool>> press)
    {
        lock (gate)
        {
            if (pages.GetValueOrDefault(type) == press) pages.Remove(type);
        }
    }

    /// <summary>
    /// Lets a page go one step back: out of a field, out of a list of keys, or from an item to where it was opened.
    /// </summary>
    /// <param name="type">The window.</param>
    /// <returns>False when there is no step back left, so the window can close.</returns>
    public async Task<bool> GoBackAsync(SidekickViewType type)
    {
        try
        {
            return await PressAsync(type, Escape).WaitAsync(Patience);
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    private void OnKeyDown(string key)
    {
        if (input is { IsRecordingKeybind: true }) return;

        var type = viewLocator.IsFocused(SidekickViewType.Overlay) ? SidekickViewType.Overlay : viewLocator.IsFocused(SidekickViewType.Standard) ? SidekickViewType.Standard : (SidekickViewType?)null;

        // The hotkey that closes the window with Esc asks the page itself.
        if (type is not { } window || (key == Escape && window == SidekickViewType.Overlay && settingsService.GetBool(SettingKeys.EscapeClosesOverlays))) return;

        _ = Task.Run(() => PressAsync(window, key));
    }

    private async Task<bool> PressAsync(SidekickViewType type, string key)
    {
        Func<string, Task<bool>>? press;
        lock (gate)
        {
            press = pages.GetValueOrDefault(type);
        }

        try
        {
            return press != null && await press(key);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "[Keys] The page could not handle a key.");
            return false;
        }
    }
}
