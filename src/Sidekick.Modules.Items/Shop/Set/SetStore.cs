using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Sidekick.Common;
using Sidekick.Game.Providers;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// Keeps the last full set in a file. Finding one takes minutes, so it must still be there after a restart or a crash.
/// </summary>
public sealed class SetStore
{
    private static readonly JsonSerializerOptions Options = new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

    private readonly ILogger<SetStore> logger;

    private readonly LeagueProvider? leagues;

    private readonly string path;

    private readonly Lock gate = new();

    private readonly SemaphoreSlim saveGate = new(1, 1);

    private SetFile? file;

    private bool isLoaded;

    /// <summary>
    /// Creates the store with the file of the app.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="leagues">Knows the league.</param>
    public SetStore(ILogger<SetStore> logger, LeagueProvider leagues)
        : this(logger, leagues, SidekickPaths.GetDataFilePath("full-set.json"))
    {
    }

    /// <summary>
    /// Creates the store with another file.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="leagues">Knows the league, or null when that doesn't matter.</param>
    /// <param name="path">The path of the file.</param>
    public SetStore(ILogger<SetStore> logger, LeagueProvider? leagues, string path)
    {
        this.logger = logger;
        this.leagues = leagues;
        this.path = path;
    }

    /// <summary>
    /// Gets the last set, or null when there is none for this league.
    /// </summary>
    public SetFile? Current
    {
        get
        {
            lock (gate)
            {
                if (!isLoaded) file = Load();
                isLoaded = true;
                return file is { League: { } league } && GetLeague() is { } current && league != current ? null : file;
            }
        }
    }

    /// <summary>
    /// Keeps a set in place of the last one.
    /// </summary>
    /// <param name="next">The set.</param>
    public void Save(SetFile next)
    {
        lock (gate)
        {
            file = next with { League = GetLeague() };
            isLoaded = true;
        }

        _ = Task.Run(WriteAsync);
    }

    private SetFile? Load()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<SetFile>(File.ReadAllText(path), Options) : null;
        }
        catch (Exception e)
        {
            // Without it, the player only has to search again.
            logger.LogWarning(e, "[Set] The last set could not be read.");
            return null;
        }
    }

    private async Task WriteAsync()
    {
        await saveGate.WaitAsync();
        try
        {
            SetFile? current;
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
            logger.LogWarning(e, "[Set] The set could not be saved.");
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
