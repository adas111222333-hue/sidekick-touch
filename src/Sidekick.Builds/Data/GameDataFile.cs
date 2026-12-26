using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sidekick.Builds.Data;

/// <summary>
/// Reads the files in the Resources folder. The names in them are short to keep the app small, see .touch/build-data/generate.py for their meaning.
/// </summary>
internal static class GameDataFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters =
        {
            new JsonStringEnumConverter(),
        },
    };

    /// <summary>Reads a file.</summary>
    /// <param name="name">The file name, e.g. "gems.json".</param>
    /// <typeparam name="T">The type for the whole file.</typeparam>
    public static T Read<T>(string name)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream($"Sidekick.Builds.Resources.{name}") ?? throw new InvalidOperationException($"The game data {name} is missing in the app.");

        return JsonSerializer.Deserialize<T>(stream, Options) ?? throw new InvalidOperationException($"The game data {name} is empty.");
    }
}
