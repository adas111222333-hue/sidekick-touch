using Sidekick.Common.Settings;
using Sidekick.Common.Settings.Input;
using Sidekick.Common.Ui.Touch;
using Sidekick.Common.Ui.Views;

namespace Sidekick.Modules.General.Keybinds;

public class CloseOverlayKeybindHandler(
    IViewLocator viewLocator,
    ISettingsService settingsService,
    TypingState typing,
    ITouchKeyboard? touchKeyboard = null) : KeybindHandler(settingsService, SettingKeys.KeyClose)
{
    private readonly ISettingsService settingsService = settingsService;

    protected override async Task<List<string?>> GetKeybinds() =>
    [
        await settingsService.GetStringAsync(SettingKeys.KeyClose)
    ];

    // The hotkey is the space bar by default. On the on-screen keyboard and in a field, it types a space.
    public override bool IsValid(string _) => viewLocator.IsOpened(SidekickViewType.Overlay) && touchKeyboard is not { WasJustTouched: true } && !(typing.IsTyping && viewLocator.IsFocused(SidekickViewType.Overlay));

    public override Task Execute(string _)
    {
        viewLocator.Close(SidekickViewType.Overlay);
        return Task.CompletedTask;
    }
}
