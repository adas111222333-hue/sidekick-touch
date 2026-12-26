using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sidekick.Builds.Storage;

/// <summary>
/// Reads and writes a set of texts as a list. The JSON library of .NET can write a read-only set, but not read it again.
/// </summary>
internal sealed class TextSetConverter : JsonConverter<IReadOnlySet<string>>
{
    /// <inheritdoc/>
    public override IReadOnlySet<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => JsonSerializer.Deserialize<HashSet<string>>(ref reader, options) ?? [];

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, IReadOnlySet<string> value, JsonSerializerOptions options) => JsonSerializer.Serialize(writer, value.Order(StringComparer.Ordinal), options);
}
