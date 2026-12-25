using Microsoft.Extensions.DependencyInjection.Extensions;
using Sidekick.Common.Settings;
using Sidekick.Common.Ui.Touch;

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
        foreach (var (key, value) in TouchSettingKeys.Defaults)
        {
            services.SetSidekickDefaultSetting(key, value);
        }

        return services;
    }
}
