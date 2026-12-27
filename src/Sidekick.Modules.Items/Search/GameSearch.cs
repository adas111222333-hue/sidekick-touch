using System.Text.RegularExpressions;

namespace Sidekick.Modules.Items.Search;

/// <summary>
/// Searches in the text of an item like the search box of the game does, to show what an expression finds.
/// </summary>
public static partial class GameSearch
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Whether the game would highlight an item.
    /// </summary>
    /// <param name="search">The expression.</param>
    /// <param name="itemText">The text of the item as the game copies it.</param>
    /// <returns>Null when the expression isn't valid.</returns>
    public static bool? Finds(string search, string itemText)
    {
        var text = GetShownText(itemText);
        try
        {
            foreach (Match part in PartRegex().Matches(search))
            {
                var pattern = part.Groups[1].Success ? part.Groups[1].Value : part.Groups[2].Value;
                var isUnwanted = pattern.StartsWith('!');
                pattern = isUnwanted ? pattern[1..] : pattern;
                if (pattern.Length > 0 && Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline, Timeout) == isUnwanted)
                {
                    return false;
                }
            }

            return true;
        }
        catch (Exception e) when (e is ArgumentException or RegexMatchTimeoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// Takes away what the game only writes for detailed descriptions: the lines about each affix, and what it could have rolled.
    /// </summary>
    /// <param name="itemText">The text of an item.</param>
    public static string GetShownText(string itemText) => RangeRegex().Replace(AffixLineRegex().Replace(itemText.Replace("\r", string.Empty), string.Empty), "$1");

    [GeneratedRegex("\"([^\"]*)\"|(\\S+)")]
    private static partial Regex PartRegex();

    [GeneratedRegex(@"^\{[^\n]*\}[ \t]*\n?", RegexOptions.Multiline)]
    private static partial Regex AffixLineRegex();

    [GeneratedRegex(@"([+-]?\d[\d,.]*)\([+-]?\d[\d,.]*(?:-[+-]?\d[\d,.]*)?\)")]
    private static partial Regex RangeRegex();
}
