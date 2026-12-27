using System.Text.RegularExpressions;

namespace Sidekick.Modules.Items.AreaInformation;

/// <summary>
/// A mod that makes a map harder.
/// </summary>
/// <param name="Id">The name it is saved under.</param>
/// <param name="Label">A short name.</param>
/// <param name="Pattern">A piece of its English text that nothing else on a waystone has. Works in the search box of the game too.</param>
/// <param name="Texts">Its texts, with # for the numbers.</param>
public sealed record WaystoneMod(string Id, string Label, string Pattern, params IReadOnlyList<string> Texts)
{
    /// <summary>
    /// Whether it is one of those that often kill, whatever the build is.
    /// </summary>
    public bool IsDangerous { get; init; }

    private Regex Regex => field ??= new Regex(Pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// Whether a line of a waystone is this mod.
    /// </summary>
    /// <param name="line">The line, with or without its numbers.</param>
    public bool IsMatch(string line) => Regex.IsMatch(line);
}
