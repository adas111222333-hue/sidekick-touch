using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sidekick.Builds.Storage;

/// <summary>
/// How guides and characters are written to disk.
/// </summary>
internal static class BuildJson
{
    /// <summary>
    /// Enums are written by name, so a new value in the middle doesn't change the meaning of old files. Missing values are left out to keep the files small.
    /// </summary>
    public static JsonSerializerOptions Options { get; } = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new JsonStringEnumConverter(),
            new TextSetConverter(),
        },
    };
}
