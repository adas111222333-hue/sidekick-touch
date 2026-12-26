using System.Text.RegularExpressions;

namespace Sidekick.Builds.Import;

/// <summary>
/// Says what a pasted text is.
/// </summary>
internal static partial class TextDetector
{
    /// <summary>Says what a text is, without loading anything.</summary>
    /// <param name="text">The text.</param>
    public static PastedTextKind Detect(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text)) return PastedTextKind.Empty;

        if (GetUrl(text) is { } url)
        {
            if (MobalyticsUrl.IsGuide(url)) return PastedTextKind.MobalyticsGuideUrl;
            if (MobalyticsUrl.IsCharacter(url)) return PastedTextKind.MobalyticsCharacterUrl;
            if (PobCode.GetRawUrl(url) != null) return PastedTextKind.PathOfBuildingUrl;
            if (new Uri(url).Host is "poe.ninja" or "www.poe.ninja") return PastedTextKind.NinjaUrl;
            if (!MobalyticsUrl.IsSite(url)) return PastedTextKind.UnsupportedUrl;

            return new Uri(url).AbsolutePath.Contains("/poe/", StringComparison.Ordinal) ? PastedTextKind.PathOfExile1 : PastedTextKind.MobalyticsOtherUrl;
        }

        if (text.Contains("__PRELOADED_STATE__", StringComparison.Ordinal) || text.Contains("\"buildVariants\"", StringComparison.Ordinal) || text.Contains("\\\"buildVariants\\\"", StringComparison.Ordinal)) return PastedTextKind.MobalyticsPage;
        if (BuildFileParser.IsBuildFile(text)) return PastedTextKind.BuildFile;
        if (ItemExpression().IsMatch(text)) return PastedTextKind.Item;
        if (text.StartsWith("<?xml", StringComparison.Ordinal) || text.StartsWith("<PathOfBuilding", StringComparison.Ordinal) || PobCode.LooksLikeCode(text))
        {
            if (PobCode.Decode(text) is { } root) return PobParser.IsFirstGame(root) ? PastedTextKind.PathOfExile1 : PastedTextKind.PathOfBuildingCode;
        }

        return !text.Contains('\n') && text.Length < 1000 && File.Exists(GetPath(text)) ? PastedTextKind.FilePath : PastedTextKind.Unknown;
    }

    /// <summary>The link in a text, also without "https://" or with words around it. Null when there is none.</summary>
    /// <param name="text">The text.</param>
    public static string? GetUrl(string text)
    {
        text = text.Trim();
        if (text.Length > 2000 || text.StartsWith('{') || text.StartsWith('<')) return null;

        var match = UrlExpression().Match(text);
        if (match.Success) return match.Value.TrimEnd('.', ',', ')', '>');

        match = ShortUrlExpression().Match(text);
        return match.Success ? "https://" + match.Value : null;
    }

    /// <summary>A path as file managers copy it: with quotes or as "file://".</summary>
    /// <param name="text">The text.</param>
    public static string GetPath(string text)
    {
        text = text.Trim().Trim('"', '\'');
        return text.StartsWith("file://", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(text, UriKind.Absolute, out var uri) ? uri.LocalPath : text;
    }

    [GeneratedRegex(@"https?://[^\s""'<>]+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlExpression();

    [GeneratedRegex(@"^(?:www\.)?(?:mobalytics\.gg|pobb\.in|poe\.ninja|poe2db\.tw|pob\.codes|maxroll\.gg|pastebin\.com)/[^\s""'<>]+$", RegexOptions.IgnoreCase)]
    private static partial Regex ShortUrlExpression();

    // "Item Class: Rings" in every language: two lines with a colon, and the lines of dashes the game writes between the parts.
    [GeneratedRegex(@"^[^\n:：]{2,40}[:：][^\n]+\n[^\n:：]{2,40}[:：][^\n]+\n[\s\S]*?--------")]
    private static partial Regex ItemExpression();
}
