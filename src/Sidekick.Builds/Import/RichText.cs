using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sidekick.Builds.Import;

/// <summary>
/// Makes plain text out of what authors write: the editor format of Mobalytics (Lexical), HTML, or the markup of the game's Build Planner.
/// </summary>
internal static partial class RichText
{
    /// <summary>Longer texts are cut. They are hints while playing, not the guide itself.</summary>
    private const int MaxLength = 6000;

    /// <summary>Plain text for a JSON value that holds a rich text.</summary>
    /// <param name="element">The value.</param>
    public static string FromJson(JsonElement? element)
    {
        if (element is not { } value) return "";
        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString() ?? "";
            if (!text.TrimStart().StartsWith('{')) return FromHtml(text);

            // The editor format saved as text inside the JSON.
            try
            {
                using var inner = JsonDocument.Parse(text);
                return FromJson(inner.RootElement);
            }
            catch (JsonException)
            {
                return Clean(text);
            }
        }

        if (value.At("root") == null && value.At("value") is { } wrapped) return FromJson(wrapped);

        var result = new StringBuilder();
        Write(value.At("root") ?? value, result, 0);
        return Clean(result.ToString());
    }

    /// <summary>Plain text for HTML.</summary>
    /// <param name="html">The HTML, or plain text.</param>
    public static string FromHtml(string html)
    {
        if (html.Contains('<'))
        {
            html = ScriptExpression().Replace(html, "");
            html = ListItemExpression().Replace(html, "\n- ");
            html = BlockExpression().Replace(html, "\n");
            html = TagExpression().Replace(html, "");
        }

        return Clean(WebUtility.HtmlDecode(html));
    }

    /// <summary>Plain text for the markup of .build files, e.g. "&lt;red&gt;{Take this first}".</summary>
    /// <param name="text">The text with markup.</param>
    public static string FromGameMarkup(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";

        // Marks can be nested, so take out the inner ones until none is left.
        string before;
        do
        {
            before = text;
            text = GameMarkExpression().Replace(text, "$1");
        }
        while (text != before);

        return Clean(text);
    }

    private static void Write(JsonElement node, StringBuilder result, int depth)
    {
        if (depth > 60) return;

        if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in node.EnumerateArray()) Write(child, result, depth + 1);
            return;
        }

        if (node.ValueKind != JsonValueKind.Object) return;

        var type = node.Text("type");
        switch (type)
        {
            case "text":
                result.Append(node.At("text") is { ValueKind: JsonValueKind.String } text ? text.GetString() : "");
                break;
            case "linebreak":
                result.Append('\n');
                break;
            case "listitem":
                result.Append("- ");
                break;
            default:
                // Icons of gems, items and passives in the text are their own nodes with a label.
                if (node.At("children") == null) result.Append(node.Text("label") ?? node.Text("name"));
                break;
        }

        foreach (var child in node.Items("children")) Write(child, result, depth + 1);
        if (type is "paragraph" or "heading" or "listitem" or "quote") result.Append('\n');
    }

    private static string Clean(string text)
    {
        text = text.Replace("\r", "").Replace('\u00a0', ' ').Replace("\u200b", "");
        text = SpaceExpression().Replace(text, " ");
        text = LineExpression().Replace(text, "\n\n").Trim();
        return text.Length <= MaxLength ? text : text[..MaxLength].TrimEnd() + " …";
    }

    [GeneratedRegex(@"<(script|style|noscript|svg)\b.*?</\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptExpression();

    [GeneratedRegex(@"<li\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ListItemExpression();

    [GeneratedRegex(@"</?(p|h[1-6]|br|ul|ol|div|tr|table)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockExpression();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagExpression();

    [GeneratedRegex(@"<(?:[a-z]+|rgb\([\d,\s]+\))>\{([^{}]*)\}", RegexOptions.IgnoreCase)]
    private static partial Regex GameMarkExpression();

    [GeneratedRegex("[ \t]+")]
    private static partial Regex SpaceExpression();

    [GeneratedRegex(@"\n\s*\n\s*")]
    private static partial Regex LineExpression();
}
