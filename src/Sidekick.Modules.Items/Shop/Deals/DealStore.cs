using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Sidekick.Common;
using Sidekick.Game.Providers;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// Keeps the found deals in a file, with what the player doesn't want to see and what was looked at last.
/// </summary>
public sealed class DealStore
{
    private static readonly JsonSerializerOptions Options = new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

    private readonly ILogger<DealStore> logger;

    private readonly LeagueProvider? leagues;

    private readonly string path;

    private readonly Lock gate = new();

    private readonly SemaphoreSlim saveGate = new(1, 1);

    private DealFile? file;

    private bool isLoaded;

    /// <summary>
    /// Creates the store with the file of the app.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="leagues">Knows the league.</param>
    public DealStore(ILogger<DealStore> logger, LeagueProvider leagues)
        : this(logger, leagues, SidekickPaths.GetDataFilePath("deals.json"))
    {
    }

    /// <summary>
    /// Creates the store with another file.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="leagues">Knows the league, or null when that doesn't matter.</param>
    /// <param name="path">The path of the file.</param>
    public DealStore(ILogger<DealStore> logger, LeagueProvider? leagues, string path)
    {
        this.logger = logger;
        this.leagues = leagues;
        this.path = path;
    }

    /// <summary>
    /// Gets what was kept, or nothing when it is from another league.
    /// </summary>
    public DealFile Current
    {
        get
        {
            lock (gate)
            {
                if (!isLoaded) file = Load();
                isLoaded = true;
                return file is { League: { } league } && GetLeague() is { } current && league != current ? new DealFile() : file ?? new DealFile();
            }
        }
    }

    /// <summary>
    /// Keeps something new in place of it.
    /// </summary>
    /// <param name="next">What to keep.</param>
    public void Save(DealFile next)
    {
        lock (gate)
        {
            file = next with { League = GetLeague() };
            isLoaded = true;
        }

        _ = Task.Run(WriteAsync);
    }

    private DealFile? Load()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<DealFile>(File.ReadAllText(path), Options) : null;
        }
        catch (Exception e)
        {
            // Without it, the player only has to look again.
            logger.LogWarning(e, "[Deals] The deals could not be read.");
            return null;
        }
    }

    private async Task WriteAsync()
    {
        await saveGate.WaitAsync();
        try
        {
            DealFile? current;
            lock (gate)
            {
                current = file;
            }

            // Half a file would lose everything when the app is closed meanwhile.
            var temporary = path + ".new";
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(current, Options));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "[Deals] The deals could not be saved.");
        }
        finally
        {
            saveGate.Release();
        }
    }

    private string? GetLeague()
    {
        try
        {
            return leagues?.Current.Id;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
