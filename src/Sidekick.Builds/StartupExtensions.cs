using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Engine;
using Sidekick.Builds.Games;
using Sidekick.Builds.Import;
using Sidekick.Builds.Items;
using Sidekick.Builds.Planner;
using Sidekick.Builds.Storage;

namespace Sidekick.Builds;

/// <summary>
/// Registers the services to follow a build.
/// </summary>
public static class StartupExtensions
{
    /// <summary>
    /// Adds <see cref="IBuildSession"/>, <see cref="IBuildLibrary"/>, <see cref="IGuideImporter"/>, <see cref="ICharacterTracker"/>,
    /// <see cref="IBuildAdvisor"/>, <see cref="IItemAdvisor"/>, <see cref="IGamePlanner"/>, <see cref="IBuildGameData"/> and
    /// <see cref="ICampaignData"/>, all as singletons. Nothing is read or started before <see cref="IBuildSession.StartAsync"/>.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="dataFolder">The folder for guides and characters, e.g. <c>SidekickPaths.GetDataFilePath("builds")</c>.</param>
    public static IServiceCollection AddSidekickBuilds(this IServiceCollection services, string dataFolder)
    {
        services.AddLogging();
        services.TryAddSingleton(new BuildsOptions
        {
            DataFolder = dataFolder,
        });

        services.TryAddSingleton<BuildGameData>();
        services.TryAddSingleton<IBuildGameData>(x => x.GetRequiredService<BuildGameData>());
        services.TryAddSingleton<ICampaignData, CampaignData>();
        services.TryAddSingleton<GameFolders>();

        services.AddHttpClient(WebLoader.ClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);

            // An honest name, so that websites can see who asks.
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"SidekickTouch/{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0"}");
        });
        services.TryAddSingleton<WebLoader>();
        services.TryAddSingleton<RewardMatcher>();
        services.TryAddSingleton<GuideFinisher>();
        services.TryAddSingleton<MobalyticsParser>();
        services.TryAddSingleton<MobalyticsCharacterParser>();
        services.TryAddSingleton<BuildFileParser>();
        services.TryAddSingleton<PobParser>();
        services.TryAddSingleton<IGuideImporter, GuideImporter>();

        services.TryAddSingleton<IBuildLibrary, BuildLibrary>();
        services.TryAddSingleton<ICharacterTracker, CharacterTracker>();
        services.TryAddSingleton<IBuildAdvisor, BuildAdvisor>();
        services.TryAddSingleton<IItemAdvisor, ItemAdvisor>();
        services.TryAddSingleton<IGamePlanner, GamePlanner>();
        services.TryAddSingleton<IBuildSession, BuildSession>();
        services.TryAddSingleton(EngineFiles.Default);
        services.TryAddSingleton<IDamageEngine, DamageEngine>();
        return services;
    }
}
