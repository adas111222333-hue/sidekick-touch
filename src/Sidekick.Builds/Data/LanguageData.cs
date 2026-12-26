using System.Text.Json.Serialization;

namespace Sidekick.Builds.Data;

/// <summary>
/// Names of classes and item classes in the other languages of the game, with their English names.
/// </summary>
internal sealed class LanguageData
{
    private readonly Dictionary<string, string> classes = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, string> itemClasses = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Reads the file.</summary>
    public LanguageData()
    {
        var file = GameDataFile.Read<LanguageFile>("languages.json");

        // Some languages only differ in upper and lower case, e.g. "Frascos de Vida" and "Frascos de vida".
        foreach (var (name, english) in file.ItemClasses) itemClasses.TryAdd(name, english);
        foreach (var row in file.Classes) classes.TryAdd(row.Name, row.English);
    }

    /// <summary>The English name of a class or ascendancy, or the name itself when it isn't known.</summary>
    /// <param name="name">The name in any language.</param>
    public string GetClass(string name) => classes.GetValueOrDefault(name.Trim(), name.Trim());

    /// <summary>The English name of an item class, or the name itself when it isn't known.</summary>
    /// <param name="name">The name in any language.</param>
    public string GetItemClass(string name) => itemClasses.GetValueOrDefault(name.Trim(), name.Trim());

    private sealed record LanguageFile(Dictionary<string, string> ItemClasses, IReadOnlyList<ClassRow> Classes);

    private sealed record ClassRow
    {
        [JsonPropertyName("n")]
        public string Name { get; init; } = "";

        [JsonPropertyName("e")]
        public string English { get; init; } = "";
    }
}
