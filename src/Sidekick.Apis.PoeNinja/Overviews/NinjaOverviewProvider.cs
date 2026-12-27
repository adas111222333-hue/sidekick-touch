using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Sidekick.Apis.PoeNinja.Clients;
using Sidekick.Apis.PoeNinja.Exchange.Models;
using Sidekick.Apis.PoeNinja.Stash.Models;
using Sidekick.Common.Cache;
using Sidekick.Common.Settings;
using Sidekick.Game.Providers;

namespace Sidekick.Apis.PoeNinja.Overviews;

/// <summary>
/// Gets the overviews of poe.ninja. It uses the same cache files as the providers for single items, so nothing is asked for twice.
/// </summary>
/// <param name="ninjaClient">Asks poe.ninja.</param>
/// <param name="settingsService">Knows the game.</param>
/// <param name="cacheProvider">Keeps the answers.</param>
/// <param name="leagueProvider">Knows the league.</param>
/// <param name="logger">The logger.</param>
public sealed class NinjaOverviewProvider(
    INinjaClient ninjaClient,
    ISettingsService settingsService,
    ICacheProvider cacheProvider,
    LeagueProvider leagueProvider,
    ILogger<NinjaOverviewProvider> logger) : INinjaOverviewProvider
{
    /// <summary>
    /// The same times as for single items.
    /// </summary>
    private static readonly TimeSpan ExchangeAge = TimeSpan.FromHours(1);

    private static readonly TimeSpan StashAge = TimeSpan.FromHours(2);

    /// <summary>
    /// How long it isn't tried again after it failed. A list asks for many kinds at once, and without a connection each of them would wait on its own.
    /// </summary>
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private readonly ConcurrentDictionary<string, Lazy<Task<object?>>> running = new();

    private readonly ConcurrentDictionary<string, DateTimeOffset> failed = new();

    /// <inheritdoc/>
    public async Task<ApiExchangeOverview?> GetExchangeAsync(string type, CancellationToken cancellationToken = default)
    {
        if (GetLeague() is not { } league) return null;

        var key = $"PoeNinjaExchange_{league}_{type}";
        return (ApiExchangeOverview?)await ShareAsync(key, async () => await GetAsync<ApiExchangeOverview>(key, type, "economy/exchange/current/overview", ExchangeAge, x => x.LastUpdated, (x, time) => x.LastUpdated = time, x => x.Lines.Count > 0), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<ApiStashOverview?> GetStashAsync(string type, CancellationToken cancellationToken = default)
    {
        if (GetLeague() is not { } league) return null;

        var key = $"PoeNinjaStash_{league}_{type}";
        return (ApiStashOverview?)await ShareAsync(key, async () => await GetAsync<ApiStashOverview>(key, type, "economy/stash/current/item/overview", StashAge, x => x.LastUpdated, (x, time) => x.LastUpdated = time, x => x.Lines.Count > 0), cancellationToken);
    }

    /// <summary>
    /// Lets everybody who wants the same wait for the same answer. Who goes away only stops waiting, the answer is still good for the cache.
    /// </summary>
    private async Task<object?> ShareAsync(string key, Func<Task<object?>> load, CancellationToken cancellationToken)
    {
        var task = running.GetOrAdd(key, _ => new Lazy<Task<object?>>(() => Task.Run(async () =>
        {
            try
            {
                return await load();
            }
            finally
            {
                running.TryRemove(key, out var _);
            }
        })));
        return await task.Value.WaitAsync(cancellationToken);
    }

    private async Task<TOverview?> GetAsync<TOverview>(string key, string type, string path, TimeSpan age, Func<TOverview, DateTimeOffset> getTime, Action<TOverview, DateTimeOffset> setTime, Func<TOverview, bool> isValid)
        where TOverview : class
    {
        var known = await cacheProvider.Get(key, isValid);
        if (known != null && DateTimeOffset.Now - getTime(known) <= age) return known;
        if (failed.TryGetValue(key, out var last) && DateTimeOffset.Now - last < RetryAfter) return known;

        try
        {
            var response = await ninjaClient.Fetch<TOverview>(await settingsService.GetGameAsync(), path, new Dictionary<string, string?> { ["type"] = type }).WaitAsync(Timeout);
            if (response != null && isValid(response))
            {
                setTime(response, DateTimeOffset.Now);
                await cacheProvider.Set(key, response);
                failed.TryRemove(key, out _);
                return response;
            }
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "[PoeNinja] The prices of {Type} could not be loaded.", type);
        }

        // Old prices that say how old they are help more than none.
        failed[key] = DateTimeOffset.Now;
        return known;
    }

    /// <summary>
    /// Gets the league, or null before the player chose one.
    /// </summary>
    private string? GetLeague()
    {
        try
        {
            return leagueProvider.Current.Id;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
