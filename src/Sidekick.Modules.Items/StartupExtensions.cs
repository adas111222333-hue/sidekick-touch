using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sidekick.Common;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Modules.Items.AreaInformation;
using Sidekick.Modules.Items.Keybinds;
using Sidekick.Modules.Items.QuickPrice;
using Sidekick.Modules.Items.Recent;
using Sidekick.Modules.Items.Shop;
using Sidekick.Modules.Items.Shop.Deals;
using Sidekick.Modules.Items.Shop.List;
using Sidekick.Modules.Items.Shop.Offers;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Shop.Round;
using Sidekick.Modules.Items.Shop.Saved;
using Sidekick.Modules.Items.Shop.Sell;
using Sidekick.Modules.Items.Shop.Set;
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
        services.TryAddScoped<PriceCheckService>();
        services.TryAddSingleton<PriceEstimator>();
        services.TryAddSingleton<ItemComparer>();
        services.TryAddSingleton<RecentItems>();
        services.TryAddTransient<UpgradeFinder>();
        services.TryAddSingleton<UpgradeMemory>();
        services.TryAddSingleton<MarketPrices>();
        services.TryAddSingleton<ShopBook>();
        services.TryAddSingleton<ShopPlace>();
        services.TryAddSingleton<TradePace>();
        services.TryAddSingleton<SellPricer>();
        services.TryAddSingleton<SellPile>();
        services.TryAddTransient<AffordableChoice>();
        services.TryAddSingleton<UpgradeRound>();
        services.TryAddSingleton<Worth.ItemWorth>();
        services.TryAddSingleton<Worth.IItemWorth>(x => x.GetRequiredService<Worth.ItemWorth>());
        services.TryAddSingleton<DealStore>();
        services.TryAddSingleton<DealFinder>();
        services.TryAddTransient<Extras.ExtraAdviser>();
        services.TryAddTransient<Craft.RoomAdviser>();
        services.AddSidekickInitializableService<Shop.Deals.DealOpener>();
        services.TryAddSingleton<SetStore>();
        services.TryAddSingleton<SetBuilder>();
        services.TryAddTransient<ShoppingListBuilder>();
        services.TryAddTransient<ShoppingPrices>();
        services.TryAddSingleton<StageAdviser>();
        services.TryAddTransient<StageCosts>();
        services.TryAddTransient<OfferFinder>();
        services.TryAddTransient<OfferMemory>();
        services.TryAddTransient<SavedChecker>();
        services.TryAddTransient<ShopRunner>();
        services.TryAddSingleton<SearchMemory>();
        services.TryAddSingleton<WaystoneRatings>();
        services.TryAddSingleton<WhisperReader>();
        services.AddSidekickInitializableService<WhisperWatcher>();
        if (OperatingSystem.IsLinux())
        {
            // The platform is added last and keeps what is there already.
            services.TryAddSingleton<IGameLogProvider, LogWhisperProvider>();
        }


        services.TryAddTransient<ItemCopier>();
        services.AddSidekickInputHandler<PriceCheckItemKeybindHandler>();
        services.AddSidekickInputHandler<AddToSellPileKeybindHandler>();
        services.AddSidekickInputHandler<GoToDealKeybindHandler>();

        services.SetSidekickDefaultSetting(SettingKeys.KeyOpenPriceCheck, "Ctrl+D");
        services.SetSidekickDefaultSetting(SettingKeys.PriceCheckPredictionEnabled, true);
        services.SetSidekickDefaultSetting(ToolSettingKeys.DetailedCopy, true);
        services.SetSidekickDefaultSetting(ToolSettingKeys.ItemInfoFolded, true);

        return services;
    }
}
