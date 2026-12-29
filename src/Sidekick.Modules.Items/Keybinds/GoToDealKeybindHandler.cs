using Sidekick.Common.Notices;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Common.Settings.Input;

namespace Sidekick.Modules.Items.Keybinds;

/// <summary>
/// Goes to the last deal the player was told about, without a way through the pages.
/// </summary>
/// <param name="processProvider">Knows whether the game is in front.</param>
/// <param name="settingsService">Knows the key.</param>
/// <param name="notices">Knows the last deal.</param>
public class GoToDealKeybindHandler(IProcessProvider processProvider, ISettingsService settingsService, NoticeBoard notices)
    : KeybindHandler(settingsService, DesktopSettingKeys.GoToDeal)
{
    private readonly ISettingsService settingsService = settingsService;

    /// <inheritdoc/>
    protected override async Task<List<string?>> GetKeybinds() => [await settingsService.GetStringAsync(DesktopSettingKeys.GoToDeal)];

    /// <inheritdoc/>
    public override bool IsValid(string keybind) => processProvider.IsPathOfExileInFocus && notices.GetGo() != null;

    /// <inheritdoc/>
    public override Task Execute(string keybind) => notices.GetGo()?.Invoke() ?? Task.CompletedTask;
}
