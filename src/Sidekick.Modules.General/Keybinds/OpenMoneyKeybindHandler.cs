using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Common.Ui.Views;

namespace Sidekick.Modules.General.Keybinds;

/// <summary>
/// Opens the page with deals, sales and prices.
/// </summary>
public class OpenMoneyKeybindHandler(IViewLocator viewLocator, IProcessProvider processProvider, ISettingsService settingsService, LastPage lastPage)
    : OpenPageKeybindHandler(viewLocator, processProvider, settingsService, lastPage, DesktopSettingKeys.OpenMoney, "/money");
