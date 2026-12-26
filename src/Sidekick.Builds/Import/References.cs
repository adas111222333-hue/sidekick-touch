using System.Text.Json;

namespace Sidekick.Builds.Import;

/// <summary>
/// An older form of the site's data keeps every object once in a big table and points to it with { "__ref": "Type:id" }.
/// </summary>
internal sealed class References
{
    private readonly JsonElement? table;

    /// <summary>Finds the table.</summary>
    /// <param name="root">The whole data.</param>
    public References(JsonElement root)
    {
        // The table is always the object that holds the queries themselves.
        table = root.Objects().Where(x => x.At("ROOT_QUERY") != null).Select(x => (JsonElement?)x).FirstOrDefault();
    }

    /// <summary>The object a reference points to, or the element itself.</summary>
    /// <param name="element">The element.</param>
    public JsonElement Resolve(JsonElement element) => element.Text("__ref") is { } key && table is { } value && value.TryGetProperty(key, out var target) ? target : element;
}
