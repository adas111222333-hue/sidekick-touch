using System.Text.RegularExpressions;

namespace Sidekick.Modules.Builds;

/// <summary>
/// Knows the lines of an item text, to show them the way the game does.
/// </summary>
public static partial class ItemLines
{
    /// <summary>
    /// Gets the name of the passive that a line gives, like "Blur" for "Allocates Blur (enchant)", or null.
    /// </summary>
    /// <param name="line">The line.</param>
    public static string? GetPassive(string line) => PassiveExpression().Match(line) is { Success: true } match ? match.Groups[1].Value : null;

    /// <summary>
    /// Gets a line without the marks that say nothing to a player.
    /// </summary>
    /// <param name="line">The line.</param>
    public static string Clean(string line) => line.Replace(" (implicit)", string.Empty).Replace("(enchant)", "(enchanted)");

    /// <summary>
    /// Gets the color class of a line.
    /// </summary>
    /// <param name="line">The line.</param>
    public static string GetColor(string line) => line switch
    {
        "Corrupted" or "Twice Corrupted" or "Unidentified" => "text-red-400",
        "Mirrored" or "Sanctified" => "text-cyan-300",
        _ when line.StartsWith("Allocates ", StringComparison.Ordinal) => "text-amber-300",
        _ when line.StartsWith("Grants Skill", StringComparison.Ordinal) => "text-cyan-200",
        _ when line.EndsWith("(rune)", StringComparison.Ordinal) || line.EndsWith("(enchant)", StringComparison.Ordinal) => "text-indigo-300",
        _ when line.EndsWith("(fractured)", StringComparison.Ordinal) => "text-yellow-300",
        _ when line.EndsWith("(desecrated)", StringComparison.Ordinal) => "text-lime-300",
        _ when PropertyExpression().IsMatch(line) => "text-stone-300",
        _ => "text-sky-200",
    };

    [GeneratedRegex(@"^Allocates (.+?)(?: \([a-z]+\))?$")]
    private static partial Regex PassiveExpression();

    /// <summary>
    /// "Armour: 120" or the headline of the requirements. Stats have no colon behind a few words.
    /// </summary>
    [GeneratedRegex(@"^[A-Za-z ,.]+:( |$)")]
    private static partial Regex PropertyExpression();
}
