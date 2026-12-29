using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Sidekick.Common.Debugging;
using Sidekick.Common.Settings;
using Sidekick.Game;
using Blazicons;
using Sidekick.Common.Ui.Localization;
namespace Sidekick.Common.Ui.Navigation;

public class NavigationItemProvider(
    IStringLocalizer<UiResources> resources,
    IOptions<SidekickConfiguration> configuration,
    DebugService debugService,
    ISettingsService settingsService)
{
    public abstract record NavigationEntry;

    /// <param name="Also">Other addresses that belong to it.</param>
    public record NavigationItem(SvgIcon Icon, string Label, string Route, params string[] Also) : NavigationEntry
    {
        /// <summary>
        /// Whether a page belongs to it.
        /// </summary>
        /// <param name="path">The path of the page.</param>
        public bool IsFor(string path) => Also.Prepend(Route).Any(x => path == x || path.StartsWith($"{x}/", StringComparison.Ordinal));
    }

    public record NavigationSeparator : NavigationEntry;

    public List<NavigationEntry> GetItems()
    {
        var result = new List<NavigationEntry>();

        result.Add(new NavigationItem(Lucide.Compass, "Now", "/now", "/item"));

        result.Add(new NavigationItem(Lucide.Route, "Build", "/build"));

        result.Add(new NavigationItem(Lucide.Shirt, "Gear", "/gear", "/upgrade"));

        result.Add(new NavigationItem(Lucide.Coins, "Money", "/money", "/shop"));

        result.Add(new NavigationItem(Lucide.Wrench, "Tools", "/tools", "/search"));

        // The site of the game has no stash tabs of the second game for apps, so there is only an error behind this. Settings are kept in memory, so
        // the answer is there at once.
        if (configuration.Value.ApplicationType.SupportsAuthentication() && settingsService.GetGameAsync() is not { IsCompletedSuccessfully: true, Result: GameType.Poe2 })
        {
            result.Add(new NavigationItem(Lucide.PiggyBank, resources.Wealth, "/wealth"));
        }

        if (debugService.IsDeveloperMode)
        {
            result.Add(new NavigationSeparator());
            result.Add(new NavigationItem(Lucide.BugPlay, resources.DevTools, "/development"));
        }

        result.Add(new NavigationSeparator());
        result.Add(new NavigationItem(Lucide.Settings, resources.Settings, "/settings", "/help"));

        return result;
    }
}
