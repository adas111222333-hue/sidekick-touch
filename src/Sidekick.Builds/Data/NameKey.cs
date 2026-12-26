using System.Globalization;
using System.Text;

namespace Sidekick.Builds.Data;

/// <summary>
/// Makes names comparable: guides write "Tasalio's Rhythm", "tasalio-s-rhythm" or "TASALIOS RHYTHM" for the same thing.
/// </summary>
internal static class NameKey
{
    /// <summary>Only the letters and digits of a text, in lower case and without accents.</summary>
    /// <param name="text">The text.</param>
    public static string Of(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";

        var result = new StringBuilder(text.Length);
        foreach (var character in text.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(character) && CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark) result.Append(char.ToLowerInvariant(character));
        }

        return result.ToString();
    }
}
