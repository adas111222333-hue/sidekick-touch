using System.Text.Json;

namespace Sidekick.Builds.Import;

/// <summary>
/// Reads JSON of web sites that can change at any time: a missing or different value is null, never an error.
/// </summary>
internal static class JsonNavigation
{
    /// <summary>The value at a path of names, or null.</summary>
    /// <param name="element">Where to start.</param>
    /// <param name="path">The names.</param>
    public static JsonElement? At(this JsonElement? element, params ReadOnlySpan<string> path)
    {
        foreach (var name in path)
        {
            if (element is not { ValueKind: JsonValueKind.Object } value || !value.TryGetProperty(name, out var next)) return null;

            element = next;
        }

        return element is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) } ? element : null;
    }

    /// <summary>The value at a path of names, or null.</summary>
    /// <param name="element">Where to start.</param>
    /// <param name="path">The names.</param>
    public static JsonElement? At(this JsonElement element, params ReadOnlySpan<string> path) => ((JsonElement?)element).At(path);

    /// <summary>The text at a path, or null when it isn't a text or is empty.</summary>
    /// <param name="element">Where to start.</param>
    /// <param name="path">The names.</param>
    public static string? Text(this JsonElement element, params ReadOnlySpan<string> path) => element.At(path) is { ValueKind: JsonValueKind.String } value && value.GetString() is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <summary>The id of an object as text, also when it is written as a number. Null when it has none.</summary>
    /// <param name="element">The object.</param>
    public static string? Id(this JsonElement element) => element.At("id") is { ValueKind: JsonValueKind.Number } number ? number.GetRawText() : element.Text("id");

    /// <summary>The number at a path, or null. Numbers in quotes count too.</summary>
    /// <param name="element">Where to start.</param>
    /// <param name="path">The names.</param>
    public static int? Number(this JsonElement element, params ReadOnlySpan<string> path) => element.At(path) switch
    {
        { ValueKind: JsonValueKind.Number } value when value.TryGetDouble(out var number) => (int)Math.Round(number),
        { ValueKind: JsonValueKind.String } value when int.TryParse(value.GetString(), out var number) => number,
        _ => null,
    };

    /// <summary>True when the value at a path is true.</summary>
    /// <param name="element">Where to start.</param>
    /// <param name="path">The names.</param>
    public static bool IsTrue(this JsonElement element, params ReadOnlySpan<string> path) => element.At(path) is { ValueKind: JsonValueKind.True };

    /// <summary>The entries of the list at a path, or none.</summary>
    /// <param name="element">Where to start.</param>
    /// <param name="path">The names.</param>
    public static IEnumerable<JsonElement> Items(this JsonElement element, params ReadOnlySpan<string> path) => element.At(path) is { ValueKind: JsonValueKind.Array } value ? value.EnumerateArray().Where(x => x.ValueKind != JsonValueKind.Null) : [];

    /// <summary>All objects inside an element, the outer ones first.</summary>
    /// <param name="element">Where to start.</param>
    public static IEnumerable<JsonElement> Objects(this JsonElement element)
    {
        var open = new Stack<JsonElement>();
        open.Push(element);
        while (open.TryPop(out var current))
        {
            if (current.ValueKind == JsonValueKind.Object)
            {
                yield return current;
                foreach (var property in current.EnumerateObject().Reverse())
                {
                    if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array) open.Push(property.Value);
                }
            }
            else if (current.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in current.EnumerateArray().Reverse())
                {
                    if (item.ValueKind is JsonValueKind.Object or JsonValueKind.Array) open.Push(item);
                }
            }
        }
    }
}
