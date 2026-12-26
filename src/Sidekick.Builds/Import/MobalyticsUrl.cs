using System.Text.RegularExpressions;

namespace Sidekick.Builds.Import;

/// <summary>
/// Addresses of Mobalytics.
/// </summary>
internal static partial class MobalyticsUrl
{
    /// <summary>The list of builds.</summary>
    public const string Browse = "https://mobalytics.gg/poe-2/builds";

    /// <summary>The list of characters, with a search box and the button to connect an account.</summary>
    public const string BrowseCharacters = "https://mobalytics.gg/poe-2/top-characters";

    /// <summary>True for the page of a character.</summary>
    /// <param name="url">The address.</param>
    public static bool IsCharacter(string? url) => IsSite(url) && CharacterExpression().IsMatch(new Uri(url!).AbsolutePath);

    /// <summary>The address of a character without language and tracking.</summary>
    /// <param name="url">The address.</param>
    public static string NormalizeCharacter(string url)
    {
        var match = CharacterExpression().Match(new Uri(url).AbsolutePath);
        return match.Success ? $"https://mobalytics.gg/poe-2/{match.Groups["page"].Value}" : url;
    }

    /// <summary>The name of the character in the address, or null.</summary>
    /// <param name="url">The address.</param>
    public static string? GetCharacter(string? url) => IsCharacter(url) ? Uri.UnescapeDataString(new Uri(url!).AbsolutePath.TrimEnd('/').Split('/')[^1]) : null;

    /// <summary>True for any page of the site.</summary>
    /// <param name="url">The address.</param>
    public static bool IsSite(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http" && uri.Host is "mobalytics.gg" or "www.mobalytics.gg";

    /// <summary>True for a build guide of Path of Exile 2.</summary>
    /// <param name="url">The address.</param>
    public static bool IsGuide(string? url) => IsSite(url) && GuideExpression().IsMatch(new Uri(url!).AbsolutePath);

    /// <summary>The address without language, tracking and the opened tab, so the same guide always has the same one.</summary>
    /// <param name="url">The address of a guide.</param>
    public static string Normalize(string url)
    {
        var match = GuideExpression().Match(new Uri(url).AbsolutePath);
        return match.Success ? $"https://mobalytics.gg/poe-2/{match.Groups["page"].Value.ToLowerInvariant()}" : url;
    }

    /// <summary>The last part of the address, which names the guide.</summary>
    /// <param name="url">The address.</param>
    public static string? GetSlug(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.AbsolutePath.TrimEnd('/').Split('/')[^1].ToLowerInvariant() : null;

    /// <summary>The author in the address of a profile page, or null.</summary>
    /// <param name="url">The address.</param>
    public static string? GetAuthor(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && ProfileExpression().Match(uri.AbsolutePath) is { Success: true } match ? Uri.UnescapeDataString(match.Groups[1].Value) : null;

    [GeneratedRegex("^/(?:[a-z]{2}(?:[_-][a-z]{2})?/)?poe-2/(?<page>(?:profile/[^/]+/)?builds/[^/]+)/?$", RegexOptions.IgnoreCase)]
    private static partial Regex GuideExpression();

    [GeneratedRegex("^/(?:[a-z]{2}(?:[_-][a-z]{2})?/)?poe-2/(?<page>profile/[^/]+/characters/[^/]+)/?$", RegexOptions.IgnoreCase)]
    private static partial Regex CharacterExpression();

    [GeneratedRegex("/profile/([^/]+)/", RegexOptions.IgnoreCase)]
    private static partial Regex ProfileExpression();
}
