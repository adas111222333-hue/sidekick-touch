using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Common.Settings.Input;
using Sidekick.Common.Ui.Views;

namespace Sidekick.Modules.General.Keybinds;

/// <summary>
/// Opens Sidekick above the game with a key, and closes it with the same one.
/// </summary>
/// <param name="viewLocator">Opens and closes the window.</param>
/// <param name="processProvider">Knows whether the game is in front.</param>
/// <param name="settingsService">Has the key.</param>
/// <param name="lastPage">Knows where the player was.</param>
/// <param name="settingKey">The setting with the key.</param>
/// <param name="page">The page the key is for.</param>
public abstract class OpenPageKeybindHandler(
    IViewLocator viewLocator,
    IProcessProvider processProvider,
    ISettingsService settingsService,
    LastPage lastPage,
    string settingKey,
    string page) : KeybindHandler(settingsService, settingKey)
{
    private readonly ISettingsService settingsService = settingsService;

    /// <summary>
    /// Gets where the player was.
    /// </summary>
    protected LastPage LastPage => lastPage;

    /// <inheritdoc/>
    protected override async Task<List<string?>> GetKeybinds() => [await settingsService.GetStringAsync(SettingKey)];

    /// <inheritdoc/>
    public override bool IsValid(string keybind) => processProvider.IsPathOfExileInFocus || viewLocator.IsFocused(SidekickViewType.Overlay);

    /// <inheritdoc/>
    public override Task Execute(string keybind)
    {
        if (viewLocator.IsOpened(SidekickViewType.Overlay) && IsShown())
        {
            viewLocator.Close(SidekickViewType.Overlay);
            return Task.CompletedTask;
        }

        // The keys inside of the window only work when it has the keyboard. A price check leaves that to the game.
        viewLocator.Open(SidekickViewType.Overlay, GetPage());
        viewLocator.Focus(SidekickViewType.Overlay);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Gets the page to open.
    /// </summary>
    protected virtual string GetPage() => page;

    /// <summary>
    /// Whether the open window already shows what the key is for, so it closes it.
    /// </summary>
    protected virtual bool IsShown() => LastPage.IsBelow(lastPage.Shown, page);
}
