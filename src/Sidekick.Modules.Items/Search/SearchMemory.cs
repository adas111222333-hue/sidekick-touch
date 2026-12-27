using Microsoft.Extensions.Logging;
using Sidekick.Common.Settings;

namespace Sidekick.Modules.Items.Search;

/// <summary>
/// Remembers what was picked in the search helper and the searches the player saved, also after a restart.
/// </summary>
/// <param name="settingsService">Stores them.</param>
/// <param name="logger">The logger.</param>
public sealed class SearchMemory(ISettingsService settingsService, ILogger<SearchMemory> logger)
{
    private readonly SemaphoreSlim gate = new(1, 1);

    private Dictionary<SearchKind, SearchChoices>? choices;

    private List<SavedSearch> saved = [];

    /// <summary>
    /// Raised when the saved searches changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// What the player searches in.
    /// </summary>
    public SearchKind Kind { get; set; }

    /// <summary>
    /// Gets the searches the player saved, the last one first.
    /// </summary>
    public IReadOnlyList<SavedSearch> Saved => saved;

    /// <summary>
    /// Reads everything the first time.
    /// </summary>
    public async Task LoadAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (choices != null)
            {
                return;
            }

            saved = await settingsService.GetObjectAsync<List<SavedSearch>>(ToolSettingKeys.SavedSearches) ?? [];
            choices = await settingsService.GetObjectAsync<Dictionary<SearchKind, SearchChoices>>(ToolSettingKeys.SearchChoices) ?? [];
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "[Search] The searches could not be read.");
            choices = [];
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Gets what is picked for a kind of items.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public SearchChoices Get(SearchKind kind) => (choices ??= []).TryGetValue(kind, out var found) ? found : choices[kind] = new SearchChoices();

    /// <summary>
    /// Picks something else.
    /// </summary>
    /// <param name="kind">The kind of items.</param>
    /// <param name="value">What to pick.</param>
    public Task SetAsync(SearchKind kind, SearchChoices value)
    {
        (choices ??= [])[kind] = value;
        return SaveChoicesAsync();
    }

    /// <summary>
    /// Stores the choices after they changed.
    /// </summary>
    public Task SaveChoicesAsync() => settingsService.SetAsync(ToolSettingKeys.SearchChoices, choices);

    /// <summary>
    /// Saves a search. One with the same name is replaced.
    /// </summary>
    /// <param name="search">The search.</param>
    public Task SaveAsync(SavedSearch search)
    {
        saved = [search, .. saved.Where(x => !IsSame(x, search))];
        return StoreAsync();
    }

    /// <summary>
    /// Removes a saved search.
    /// </summary>
    /// <param name="search">The search.</param>
    public Task RemoveAsync(SavedSearch search)
    {
        saved = [.. saved.Where(x => !IsSame(x, search))];
        return StoreAsync();
    }

    private static bool IsSame(SavedSearch one, SavedSearch other) => string.Equals(one.Name, other.Name, StringComparison.OrdinalIgnoreCase);

    private async Task StoreAsync()
    {
        await settingsService.SetAsync(ToolSettingKeys.SavedSearches, saved);
        Changed?.Invoke();
    }
}
