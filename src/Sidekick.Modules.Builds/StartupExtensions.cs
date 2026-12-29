using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Sidekick.Builds;
using Sidekick.Common;
using Sidekick.Common.Ui.Views;
using Sidekick.Modules.Builds.Art;
using Sidekick.Modules.Builds.Characters;

namespace Sidekick.Modules.Builds;

/// <summary>
/// Startup configuration functions for following a build.
/// </summary>
public static class StartupExtensions
{
    /// <summary>
    /// Adds the pages to follow a build, and the services behind them.
    /// </summary>
    public static IServiceCollection AddSidekickBuildPages(this IServiceCollection services)
    {
        services.AddSidekickModule(typeof(StartupExtensions).Assembly);
        services.AddSidekickBuilds(SidekickPaths.GetDataFilePath("builds"));
        services.AddTransient<GuideFollower>();
        services.AddSingleton<BuildPlace>();
        services.AddSingleton<GearCollector>();
        services.AddSingleton<OutsideBrowser>();
        services.AddSingleton<CharacterCodeWatcher>();
        services.AddSingleton<GuidePageWatcher>();
        services.AddSingleton<GameArtCache>();
        services.AddTransient<IStartupFilter, GameArtStartupFilter>();
        services.AddSidekickInitializableService<BuildHints>();
        PageWatch.Stuck = BuildRescue.OnStuck;
        return services;
    }
}
