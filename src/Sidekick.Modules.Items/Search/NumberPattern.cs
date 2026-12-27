namespace Sidekick.Modules.Items.Search;

/// <summary>
/// Writes "at least this number" as a regular expression, since the search of the game can't compare numbers.
/// </summary>
public static class NumberPattern
{
    /// <summary>
    /// Gets a pattern for all whole numbers from a minimum on. It has a group around it when it has more than one part.
    /// </summary>
    /// <param name="minimum">The lowest number that counts.</param>
    /// <param name="maximum">The highest number there is. Longer numbers than this aren't looked for, which keeps the pattern short.</param>
    /// <param name="isStartKnown">
    /// Whether the pattern before the number ends right where the number starts. Otherwise the end of a longer number is enough: when "35" in
    /// "135" is at least 30, then so is 135. That needs fewer characters.
    /// </param>
    public static string AtLeast(int minimum, int maximum, bool isStartKnown = false)
    {
        minimum = Math.Max(0, minimum);
        maximum = Math.Max(minimum, maximum);
        if (minimum <= 1)
        {
            // Nothing in the game says "0% increased", so every number is at least one.
            return isStartKnown ? @"\d+" : @"\d";
        }

        var digits = minimum.ToString().Select(digit => digit - '0').ToArray();
        var parts = new List<string>();

        // From the last digit to the first: the same start, then a higher digit, then anything.
        for (var index = digits.Length - 1; index >= 0; index--)
        {
            var isLast = index == digits.Length - 1;
            var from = isLast ? digits[index] : digits[index] + 1;

            // "30" to "39" and "40" to "99" are one part, "3" to "9" and then anything.
            while (index > 0 && from == 0)
            {
                index--;
                from = digits[index];
            }

            if (from > 9)
            {
                continue;
            }

            parts.Add(string.Concat(digits[..index]) + GetClass(from) + GetAnyDigits(digits.Length - index - 1));
        }

        var mostDigits = maximum.ToString().Length;
        if (mostDigits > digits.Length)
        {
            parts.Add(isStartKnown && mostDigits > digits.Length + 1 ? $@"\d{{{digits.Length + 1},{mostDigits}}}" : GetAnyDigits(digits.Length + 1));
        }

        return parts.Count == 1 ? parts[0] : $"({string.Join('|', parts)})";
    }

    private static string GetClass(int from) => from switch
    {
        0 => @"\d",
        8 => "[89]",
        9 => "9",
        _ => $"[{from}-9]",
    };

    private static string GetAnyDigits(int count) => count switch
    {
        0 => string.Empty,
        1 => @"\d",
        2 => @"\d\d",
        _ => $@"\d{{{count}}}",
    };
}
