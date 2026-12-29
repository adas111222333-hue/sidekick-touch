using Sidekick.Common.Settings;
using Sidekick.Common.Settings.Input;
using Sidekick.Common.Ui.Views;

namespace Sidekick.Modules.General.Keybinds;

public class CloseOverlayWithEscHandler : KeybindHandler
{
    private readonly ISettingsService settingsService;
    private readonly IViewLocator viewLocator;
    private readonly PageKeys pageKeys;

    public CloseOverlayWithEscHandler(
        IViewLocator viewLocator,
        PageKeys pageKeys,
        ISettingsService settingsService)
        : base(settingsService, SettingKeys.EscapeClosesOverlays)
    {
        this.viewLocator = viewLocator;
        this.pageKeys = pageKeys;
        this.settingsService = settingsService;
    }

    protected override Task<List<string?>> GetKeybinds() => Task.FromResult<List<string?>>(
    [
        "Esc",
    ]);

    public override bool IsValid(string _) => settingsService.GetBool(SettingKeys.EscapeClosesOverlays) && viewLocator.IsOpened(SidekickViewType.Overlay);

    public override async Task Execute(string _)
    {
        // With the keyboard in the window, Esc first leaves what is open in the page. The game never has more than the window to close.
        if (viewLocator.IsFocused(SidekickViewType.Overlay) && await pageKeys.GoBackAsync(SidekickViewType.Overlay)) return;

        viewLocator.Close(SidekickViewType.Overlay);
    }
}
