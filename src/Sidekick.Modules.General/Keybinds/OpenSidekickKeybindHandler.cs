using Sidekick.Common.Notices;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Common.Ui.Views;

namespace Sidekick.Modules.General.Keybinds;

/// <summary>
/// Opens Sidekick where the player left it. While a message is above the game, it opens what that one is about.
/// </summary>
public class OpenSidekickKeybindHandler(IViewLocator viewLocator, IProcessProvider processProvider, ISettingsService settingsService, LastPage lastPage, NoticeBoard notices)
    : OpenPageKeybindHandler(viewLocator, processProvider, settingsService, lastPage, DesktopSettingKeys.OpenSidekick, LastPage.Start)
{
    /// <inheritdoc/>
    protected override string GetPage() => notices.Shown?.Page ?? LastPage.Page;

    /// <summary>
    /// A price check isn't where the player was. From there, the key leads to the app, and the next time it closes that.
    /// </summary>
    protected override bool IsShown() => LastPage.IsAtPage || !LastPage.IsBelow(LastPage.Shown, "/item");
}
