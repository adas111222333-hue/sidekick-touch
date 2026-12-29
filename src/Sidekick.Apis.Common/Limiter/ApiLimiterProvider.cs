using System.Collections.Concurrent;
using System.Text.Json;

namespace Sidekick.Apis.Common.Limiter;

/// <summary>
/// Has the limits of every site that is asked.
/// </summary>
/// <param name="path">
/// The file that keeps them for the next start, or null for none. The longest limit of the trade site lasts six hours, and without the file nobody would
/// know how much of it was used.
/// </param>
public class ApiLimiterProvider(string? path = null)
{
    /// <summary>
    /// How often the file is written while there are requests.
    /// </summary>
    private static readonly TimeSpan SaveTime = TimeSpan.FromSeconds(10);

    // Requested at the same time by the API handlers and the UI, so the dictionary must be thread-safe.
    private ConcurrentDictionary<string, Lazy<LimitHandler>> Handlers { get; } = new();

    private readonly Lock gate = new();

    private Dictionary<string, SavedLimits>? saved;

    private Timer? timer;

    private bool isChanged;

    /// <summary>
    /// Gets the limits of a site.
    /// </summary>
    /// <param name="clientName">The name of the client that asks it.</param>
    public LimitHandler Get(string clientName)
    {
        // Lazy makes sure that a single handler is created per client, even when two threads ask at the same time.
        return Handlers.GetOrAdd(clientName, _ => new Lazy<LimitHandler>(() => Create(clientName))).Value;
    }

    private LimitHandler Create(string clientName)
    {
        var handler = new LimitHandler();
        if (path == null) return handler;

        lock (gate)
        {
            saved ??= Load();
            if (saved.GetValueOrDefault(clientName) is { } known) handler.Restore(known);
            timer ??= new Timer(_ => Save(), null, SaveTime, SaveTime);
        }

        handler.OnChange += () => isChanged = true;
        return handler;
    }

    private Dictionary<string, SavedLimits> Load()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, SavedLimits>>(File.ReadAllText(path)) ?? [] : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // The next answer of the site tells the counts again.
            return [];
        }
    }

    private void Save()
    {
        if (!isChanged || !gate.TryEnter()) return;

        try
        {
            isChanged = false;
            var all = Handlers.Where(x => x.Value.IsValueCreated).ToDictionary(x => x.Key, x => x.Value.Value.Save());

            // Half a file would lose everything when the app is closed meanwhile.
            var temporary = path + ".new";
            File.WriteAllText(temporary, JsonSerializer.Serialize(all));
            File.Move(temporary, path!, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            isChanged = true;
        }
        finally
        {
            gate.Exit();
        }
    }
}
