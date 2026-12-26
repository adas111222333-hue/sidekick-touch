namespace Sidekick.Builds.Import;

/// <summary>
/// Sorts "2 - Act 2" before "10 - Endgame".
/// </summary>
internal sealed class NaturalOrder : IComparer<string?>
{
    /// <summary>The only one that is needed.</summary>
    public static NaturalOrder Instance { get; } = new();

    /// <inheritdoc/>
    public int Compare(string? x, string? y)
    {
        x ??= "";
        y ??= "";
        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            int result;
            if (char.IsAsciiDigit(x[i]) && char.IsAsciiDigit(y[j]))
            {
                result = ReadNumber(x, ref i).CompareTo(ReadNumber(y, ref j));
            }
            else
            {
                result = char.ToLowerInvariant(x[i++]).CompareTo(char.ToLowerInvariant(y[j++]));
            }

            if (result != 0) return result;
        }

        return (x.Length - i).CompareTo(y.Length - j);
    }

    private static long ReadNumber(string text, ref int index)
    {
        long value = 0;
        for (; index < text.Length && char.IsAsciiDigit(text[index]); index++) value = Math.Min(value * 10 + text[index] - '0', int.MaxValue);
        return value;
    }
}
