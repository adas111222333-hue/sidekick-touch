using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Sidekick.Common.Settings;

namespace Sidekick.Modules.Items.AreaInformation;

/// <summary>
/// Remembers which mods of waystones are bad for the player's build.
/// </summary>
/// <param name="settingsService">Stores them.</param>
/// <param name="logger">The logger.</param>
public sealed partial class WaystoneRatings(ISettingsService settingsService, ILogger<WaystoneRatings> logger)
{
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <summary>
    /// The text of each mod without its numbers, and whether it is bad.
    /// </summary>
    private Dictionary<string, bool>? ratings;

    /// <summary>
    /// Reads them the first time.
    /// </summary>
    public async Task LoadAsync()
    {
        await gate.WaitAsync();
        try
        {
            ratings ??= new(await settingsService.GetObjectAsync<Dictionary<string, bool>>(ToolSettingKeys.WaystoneRatings) ?? [], StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "[Waystones] The ratings could not be read.");
            ratings = new(StringComparer.OrdinalIgnoreCase);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Gets what the player thinks of a mod: true when it is bad, false when it is fine, null when they didn't say.
    /// </summary>
    /// <param name="line">The line of the waystone.</param>
    public bool? Get(string line) => ratings?.TryGetValue(GetKey(line), out var isBad) == true ? isBad : null;

    /// <summary>
    /// Remembers what the player thinks of a mod.
    /// </summary>
    /// <param name="line">The line of the waystone.</param>
    /// <param name="isBad">Whether it is bad, or null to forget it.</param>
    public Task SetAsync(string line, bool? isBad)
    {
        ratings ??= new(StringComparer.OrdinalIgnoreCase);
        if (isBad is { } value)
        {
            ratings[GetKey(line)] = value;
        }
        else
        {
            ratings.Remove(GetKey(line));
        }

        return settingsService.SetAsync(ToolSettingKeys.WaystoneRatings, ratings);
    }

    /// <summary>
    /// Gets the known mods the player marked as bad.
    /// </summary>
    public IReadOnlyList<WaystoneMod> GetBadMods() => [.. (ratings ?? []).Where(x => x.Value).Select(x => WaystoneMods.Find(x.Key)).OfType<WaystoneMod>().Distinct()];

    private static string GetKey(string line) => NumberRegex().Replace(line, "#").Trim();

    [GeneratedRegex(@"[+-]?\d+(?:[.,]\d+)?")]
    private static partial Regex NumberRegex();
}
