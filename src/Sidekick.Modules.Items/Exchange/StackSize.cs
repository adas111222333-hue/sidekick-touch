using System.Globalization;
using System.Text.RegularExpressions;

namespace Sidekick.Modules.Items.Exchange;

/// <summary>
/// Finds out how many of a currency the player has in the stack that was checked.
/// </summary>
public static partial class StackSize
{
    /// <summary>
    /// Reads the size of the stack, or 1 when the text doesn't say it.
    /// </summary>
    /// <param name="itemText">The text of the item. The line is "Stack Size: 3/10", with other words in other languages.</param>
    public static int Read(string itemText)
    {
        var match = StackRegex().Match(itemText);

        // A stack in the currency tab can be over a thousand, and each language separates the thousands in its own way.
        return match.Success && int.TryParse(NoDigitRegex().Replace(match.Groups[1].Value, string.Empty), CultureInfo.InvariantCulture, out var size) && size > 0 ? size : 1;
    }

    [GeneratedRegex(@"^[^:\n]+: ?(\d[\d.,\u00A0\u202F ]*)/\d[\d.,\u00A0\u202F ]*\r?$", RegexOptions.Multiline)]
    private static partial Regex StackRegex();

    [GeneratedRegex(@"\D")]
    private static partial Regex NoDigitRegex();
}
