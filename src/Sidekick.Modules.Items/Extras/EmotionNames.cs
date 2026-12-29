namespace Sidekick.Modules.Items.Extras;

/// <summary>
/// The game data only has the last word of an emotion, and it is traded with its whole name.
/// </summary>
public static class EmotionNames
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Ire"] = "Diluted Liquid Ire",
        ["Guilt"] = "Diluted Liquid Guilt",
        ["Greed"] = "Diluted Liquid Greed",
        ["Paranoia"] = "Liquid Paranoia",
        ["Envy"] = "Liquid Envy",
        ["Disgust"] = "Liquid Disgust",
        ["Despair"] = "Liquid Despair",
        ["Fear"] = "Concentrated Liquid Fear",
        ["Suffering"] = "Concentrated Liquid Suffering",
        ["Isolation"] = "Concentrated Liquid Isolation",
        ["Melancholy"] = "Potent Liquid Melancholy",
        ["Ferocity"] = "Potent Liquid Ferocity",
        ["Contempt"] = "Potent Liquid Contempt",
    };

    /// <summary>
    /// Gets the name to buy it with.
    /// </summary>
    /// <param name="name">The last word, or already the whole name.</param>
    public static string Get(string name) => Names.GetValueOrDefault(name.Split(' ')[^1], name);
}
