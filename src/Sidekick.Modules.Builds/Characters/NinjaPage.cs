using System.Text.RegularExpressions;

namespace Sidekick.Modules.Builds.Characters;

/// <summary>
/// Addresses of a player's characters on poe.ninja. They are only opened in the player's browser, never read.
/// </summary>
public static partial class NinjaPage
{
    /// <summary>
    /// Gets the page of a character, or the one with all characters when it isn't clear which one it is.
    /// </summary>
    /// <param name="account">The account like "Name#1234".</param>
    /// <param name="character">The name of the character, or null.</param>
    /// <param name="leagueId">The league of the settings, like "poe2.Standard", or null.</param>
    /// <returns>The address, or null when the account has no valid name.</returns>
    public static string? Get(string? account, string? character, string? leagueId)
    {
        if (Normalize(account) is not { } name)
        {
            return null;
        }

        var page = $"https://poe.ninja/poe2/profile/{Uri.EscapeDataString(name.Replace('#', '-'))}";
        var league = leagueId?[(leagueId.IndexOf('.') + 1)..];

        // The names of hardcore, solo and private leagues are written in another way there. A made up name has spaces, a real one never does.
        var isKnown = league != null && LeagueExpression().IsMatch(league) && character != null && !character.Contains(' ');
        return isKnown ? $"{page}/{league!.Replace(" ", string.Empty).ToLowerInvariant()}/character/{Uri.EscapeDataString(character!)}" : page;
    }

    /// <summary>
    /// Gets the name of an account from what the player typed or a link to one of its pages, or null.
    /// </summary>
    /// <param name="text">The text.</param>
    public static string? Normalize(string? text)
    {
        text = Uri.UnescapeDataString(text?.Trim() ?? string.Empty);
        if (LinkExpression().Match(text) is { Success: true } link)
        {
            text = link.Groups[1].Value;
        }

        return AccountExpression().Match(text) is { Success: true } match ? $"{match.Groups[1].Value}#{match.Groups[2].Value}" : null;
    }

    [GeneratedRegex(@"^(?!(?:HC|SSF|Hardcore|Solo)\b)[A-Za-z ]+$")]
    private static partial Regex LeagueExpression();

    [GeneratedRegex(@"poe\.ninja/poe2/(?:profile|builds/[^/]+/character)/([^/?#]+)", RegexOptions.IgnoreCase)]
    private static partial Regex LinkExpression();

    [GeneratedRegex(@"^([^\s/#]+)[#-](\d{4,5})$")]
    private static partial Regex AccountExpression();
}
