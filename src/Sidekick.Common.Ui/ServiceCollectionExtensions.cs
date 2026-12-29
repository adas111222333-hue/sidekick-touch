using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sidekick.Common.Ui.Navigation;
using Sidekick.Common.Ui.Sections;
using Sidekick.Common.Ui.Utilities;
using Sidekick.Common.Ui.Views;

namespace Sidekick.Common.Ui;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSidekickCommonUi(this IServiceCollection services)
    {
        services.TryAddScoped<CurrentView>();
        services.TryAddScoped<PageWatch>();
        services.TryAddScoped<KeyListState>();

        services.TryAddSingleton<SectionService>();
        services.TryAddSingleton<LastPage>();
        services.TryAddSingleton<TypingState>();
        services.TryAddSingleton<PageKeys>();
        services.TryAddSingleton<Touch.TouchMode>();
        services.TryAddScoped<SafeJsRuntime>();
        services.TryAddSingleton<NavigationItemProvider>();

        services.AddSidekickModule(typeof(ServiceCollectionExtensions).Assembly);

        return services;
    }
}
