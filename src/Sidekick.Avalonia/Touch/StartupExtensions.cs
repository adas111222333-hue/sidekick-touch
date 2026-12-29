using Microsoft.Extensions.DependencyInjection.Extensions;
using Sidekick.Avalonia.Builds;
using Sidekick.Avalonia.Notices;
using Sidekick.Avalonia.Services;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Common.Ui.Touch;
using Sidekick.Modules.Builds;
using Sidekick.Modules.Builds.Characters;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// Startup configuration functions for the touch button.
/// </summary>
public static class StartupExtensions
{
    /// <summary>
    /// Adds the touch button and the default values of its settings.
    /// </summary>
    public static IServiceCollection AddSidekickTouch(this IServiceCollection services)
    {
        services.TryAddSingleton<TouchKeyboard>();
        services.TryAddSingleton<ITouchKeyboard>(serviceProvider => serviceProvider.GetRequiredService<TouchKeyboard>());
        services.TryAddSingleton<TouchController>();
        services.TryAddSingleton<IItemPicker>(serviceProvider => serviceProvider.GetRequiredService<TouchController>());
        services.TryAddSingleton<IPlayerScreen>(serviceProvider => serviceProvider.GetRequiredService<TouchController>());
        services.TryAddSingleton<IGameTyper>(serviceProvider => serviceProvider.GetRequiredService<TouchController>());
        services.TryAddSingleton<WindowFocus>();
        services.TryAddSingleton<NoticeOverlay>();
        services.TryAddSingleton<BuildHud>();
        services.TryAddSingleton<BuildHudIcons>();
        services.TryAddSingleton<IGuideBrowser, GuideBrowser>();
        foreach (var (key, value) in TouchSettingKeys.Defaults)
        {
            services.SetSidekickDefaultSetting(key, value);
        }

        return services;
    }
}
