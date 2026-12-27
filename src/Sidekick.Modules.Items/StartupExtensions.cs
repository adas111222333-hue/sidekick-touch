using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sidekick.Common;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Modules.Items.AreaInformation;
using Sidekick.Modules.Items.Keybinds;
using Sidekick.Modules.Items.QuickPrice;
using Sidekick.Modules.Items.Recent;
using Sidekick.Modules.Items.Search;
using Sidekick.Modules.Items.Toolbox;
using Sidekick.Modules.Items.Trade;
using Sidekick.Modules.Items.Trade.Localization;
using Sidekick.Modules.Items.Upgrades;
namespace Sidekick.Modules.Items;

public static class StartupExtensions
{
    public static IServiceCollection AddSidekickItems(this IServiceCollection services)
    {
        services.AddSidekickModule(typeof(StartupExtensions).Assembly);

        services.TryAddTransient<TradeResources>();
        services.TryAddScoped<TradeService>();
        services.TryAddScoped<QuickPriceService>();
        services.TryAddSingleton<RecentItems>();
        services.TryAddTransient<UpgradeFinder>();
        services.TryAddSingleton<UpgradeMemory>();
        services.TryAddSingleton<SearchMemory>();
        services.TryAddSingleton<WaystoneRatings>();
        services.TryAddSingleton<WhisperReader>();
        if (OperatingSystem.IsLinux())
        {
            // The platform is added last and keeps what is there already.
            services.TryAddSingleton<IGameLogProvider, LogWhisperProvider>();
        }


        services.AddSidekickInputHandler<PriceCheckItemKeybindHandler>();

        services.SetSidekickDefaultSetting(SettingKeys.KeyOpenPriceCheck, "Ctrl+D");
        services.SetSidekickDefaultSetting(SettingKeys.PriceCheckPredictionEnabled, true);
        services.SetSidekickDefaultSetting(ToolSettingKeys.DetailedCopy, true);
        services.SetSidekickDefaultSetting(ToolSettingKeys.ItemInfoFolded, true);

        return services;
    }
}
