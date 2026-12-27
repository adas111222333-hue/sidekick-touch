using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Import;

/// <summary>
/// Makes plain text out of what authors write: the editor format of Mobalytics (Lexical), HTML, or the markup of the game's Build Planner.
/// </summary>
/// <remarks>
/// While a text is put together, links and headings are kept in it between characters that no text has. They come out at the end, when nothing moves any more.
/// </remarks>
internal static partial class RichText
{
    /// <summary>Longer texts are cut. No part of a guide is that long, but a page can hold anything.</summary>
    private const int MaxLength = 20000;

    private const int MaxDepth = 60;

    /// <summary>Starts a mark: this, its kind, the address of a link, <see cref="MarkText"/>, the words, <see cref="MarkEnd"/>.</summary>
    private const char MarkStart = '\uE000';

    private const char MarkText = '\uE001';

    private const char MarkEnd = '\uE002';

    private const char LinkMark = 'L';

    private const char HeadingMark = 'H';

    private const char BoldMark = 'B';

    /// <summary>Links on the site itself are written without it.</summary>
    private static readonly Uri Site = new("https://mobalytics.gg");

    /// <summary>Plain text for a JSON value that holds a rich text.</summary>
    /// <param name="element">The value.</param>
    public static string FromJson(JsonElement? element) => ReadJson(element).Text;

    /// <summary>Plain text for HTML.</summary>
    /// <param name="html">The HTML, or plain text.</param>
    public static string FromHtml(string html) => ReadHtml(html).Text;

    /// <summary>The text of a JSON value that holds a rich text, with its links.</summary>
    /// <param name="element">The value.</param>
    public static FormattedText ReadJson(JsonElement? element)
    {
        if (element is not { } value) return new FormattedText("", []);
        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString() ?? "";
            if (!text.TrimStart().StartsWith('{')) return ReadHtml(text);

            // The editor format saved as text inside the JSON.
            try
            {
                using var inner = JsonDocument.Parse(text);
                return ReadJson(inner.RootElement);
            }
            catch (JsonException)
            {
                return Finish(RemoveMarks(text));
            }
        }

        if (value.At("root") == null && value.At("value") is { } wrapped) return ReadJson(wrapped);

        var result = new StringBuilder();
        Write(value.At("root") ?? value, result, 0, 0);
        return Finish(result.ToString());
    }

    /// <summary>The text of HTML, with its links.</summary>
    /// <param name="html">The HTML, or plain text.</param>
    public static FormattedText ReadHtml(string html)
    {
        html = RemoveMarks(html);
        if (html.Contains('<'))
        {
            html = ScriptExpression().Replace(html, "");
            html = LinkExpression().Replace(html, x => Mark(LinkMark, x.Groups[2].Value, TagExpression().Replace(x.Groups[3].Value, "")));
            html = HeadingExpression().Replace(html, x => $"\n{Mark(HeadingMark, "", TagExpression().Replace(x.Groups[1].Value, ""))}\n");
            html = BoldExpression().Replace(html, x => x.Groups[2].Value.Contains(MarkStart) || x.Groups[2].Value.Contains('<') ? x.Groups[2].Value : Mark(BoldMark, "", x.Groups[2].Value));
            html = ListItemExpression().Replace(html, "\n- ");
            html = BlockExpression().Replace(html, "\n");
            html = TagExpression().Replace(html, "");
        }

        return Finish(WebUtility.HtmlDecode(html));
    }

    /// <summary>A text without any format, with the links that are written out in it.</summary>
    /// <param name="text">The text.</param>
    public static FormattedText FindLinks(string text) => new(text, AddPlainLinks(text, []));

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

        return CleanSpaces(RemoveMarks(text));
    }

    private static void Write(JsonElement node, StringBuilder result, int depth, int listDepth)
    {
        if (depth > MaxDepth) return;

        if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in node.EnumerateArray()) Write(child, result, depth + 1, listDepth);
            return;
        }

        if (node.ValueKind != JsonValueKind.Object) return;

        var type = node.Text("type") ?? "";
        switch (type)
        {
            case "text":
                // The first bit of the format is bold.
                var text = RemoveMarks(node.At("text") is { ValueKind: JsonValueKind.String } value ? value.GetString() ?? "" : "");
                result.Append((node.Number("format") & 1) == 1 ? Mark(BoldMark, "", text) : text);
                return;

            case "linebreak":
                result.Append('\n');
                return;

            case "link" or "autolink" or "button":
                var address = node.Text("url") ?? node.Text("href") ?? node.Text("fields", "url") ?? node.Text("attributes", "href");
                result.Append(Mark(LinkMark, address ?? "", WriteChildren(node, depth, listDepth) is { Length: > 0 } words ? words : node.Text("label") ?? node.Text("text") ?? ""));
                return;

            case "heading":
                result.Append(Mark(HeadingMark, "", WriteChildren(node, depth, listDepth))).Append('\n');
                return;

            case "list":
                WriteList(node, result, depth, listDepth + 1);
                return;

            case "listitem":
                WriteListItem(node, result, depth, listDepth, "- ");
                return;

            default:
                // Icons of gems, items and passives in the text are their own nodes with a label.
                if (node.At("children") == null) result.Append(RemoveMarks(node.Text("label") ?? node.Text("name") ?? ""));
                break;
        }

        foreach (var child in node.Items("children")) Write(child, result, depth + 1, listDepth);
        if (type is "tablecell") result.Append("  ");
        if (type is "paragraph" or "quote" or "tablerow") result.Append('\n');
    }

    private static void WriteList(JsonElement list, StringBuilder result, int depth, int listDepth)
    {
        // Paragraphs before a list end their line, but other nodes don't.
        if (result.Length > 0 && result[^1] != '\n') result.Append('\n');

        var isNumbered = list.Text("listType") == "number" || list.Text("tag") == "ol";
        var number = list.Number("start") ?? 1;
        foreach (var child in list.Items("children"))
        {
            // An item that only holds the next list has no text of its own.
            var isOnlyList = child.Items("children").Any() && child.Items("children").All(x => x.Text("type") == "list");
            if (isOnlyList || child.Text("type") != "listitem") Write(child, result, depth + 1, listDepth);
            else WriteListItem(child, result, depth + 1, listDepth, isNumbered ? $"{number++}. " : listDepth > 1 ? "◦ " : "- ");
        }
    }

    private static void WriteListItem(JsonElement item, StringBuilder result, int depth, int listDepth, string sign)
    {
        if (item.Items("children").Any(x => x.Text("type") != "list")) result.Append(sign);
        foreach (var child in item.Items("children")) Write(child, result, depth + 1, listDepth);
        if (result.Length > 0 && result[^1] != '\n') result.Append('\n');
    }

    private static string WriteChildren(JsonElement node, int depth, int listDepth)
    {
        var result = new StringBuilder();
        foreach (var child in node.Items("children")) Write(child, result, depth + 1, listDepth);
        return result.ToString();
    }

    /// <summary>Puts words between the signs of a mark. Words without a letter need none.</summary>
    private static string Mark(char kind, string address, string words)
    {
        if (kind == LinkMark && string.IsNullOrWhiteSpace(words)) words = address;
        return string.IsNullOrWhiteSpace(words) || kind == LinkMark && string.IsNullOrWhiteSpace(address) ? words : $"{MarkStart}{kind}{RemoveMarks(address).Trim()}{MarkText}{words}{MarkEnd}";
    }

    /// <summary>Icon fonts use the same characters.</summary>
    private static string RemoveMarks(string text) => text.IndexOfAny([MarkStart, MarkText, MarkEnd]) < 0 ? text : string.Concat(text.Where(x => x is not (MarkStart or MarkText or MarkEnd)));

    /// <summary>Takes the marks out of the text, and finds the links that have none.</summary>
    private static FormattedText Finish(string marked)
    {
        marked = CleanSpaces(marked);
        var text = new StringBuilder(marked.Length);
        var marks = new List<TextMark>();
        var open = new Stack<(int Start, char Kind, string Address)>();
        for (var i = 0; i < marked.Length; i++)
        {
            switch (marked[i])
            {
                case MarkStart when marked.IndexOf(MarkText, i) is > 0 and var end:
                    open.Push((text.Length, marked[i + 1], marked[(i + 2)..end]));
                    i = end;
                    break;

                case MarkEnd when open.TryPop(out var mark):
                    var length = text.Length - mark.Start;
                    if (length > 0 && ToMark(mark.Kind, mark.Address, mark.Start, length) is { } found) marks.Add(found);
                    break;

                case MarkStart or MarkText or MarkEnd:
                    break;

                default:
                    text.Append(marked[i]);
                    break;
            }
        }

        var plain = text.ToString();
        if (plain.Length > MaxLength)
        {
            plain = plain[..MaxLength].TrimEnd() + " …";
            marks.RemoveAll(x => x.Start + x.Length > MaxLength);
        }

        return new FormattedText(plain, AddPlainLinks(plain, marks));
    }

    private static TextMark? ToMark(char kind, string address, int start, int length) => kind switch
    {
        LinkMark => ToAddress(address) is { } url ? new TextMark(start, length, TextMarkKind.Link, url) : null,
        HeadingMark => new TextMark(start, length, TextMarkKind.Heading),
        _ => new TextMark(start, length, TextMarkKind.Bold),
    };

    /// <summary>Only addresses of web pages. A guide comes from the internet and could hold anything.</summary>
    private static string? ToAddress(string address)
    {
        address = address.Trim();
        if (address.StartsWith('/') && Uri.TryCreate(Site, address, out var own)) return own.AbsoluteUri;
        if (!address.Contains("://", StringComparison.Ordinal) && !address.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) && address.Contains('.')) address = "https://" + address;
        return Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http" && uri.Host.Length > 0 ? uri.AbsoluteUri : null;
    }

    private static List<TextMark> AddPlainLinks(string text, List<TextMark> marks)
    {
        foreach (Match match in AddressExpression().Matches(text))
        {
            var words = match.Value.TrimEnd('.', ',', ')', ']', ';', ':', '!', '?');
            if (marks.Any(x => x.Kind == TextMarkKind.Link && x.Start < match.Index + words.Length && x.Start + x.Length > match.Index)) continue;
            if (ToAddress(words) is { } url) marks.Add(new TextMark(match.Index, words.Length, TextMarkKind.Link, url));
        }

        return marks.OrderBy(x => x.Start).ThenByDescending(x => x.Length).ToList();
    }

    private static string CleanSpaces(string text)
    {
        text = text.Replace("\r", "").Replace('\u00a0', ' ').Replace("\u200b", "");
        text = SpaceExpression().Replace(text, " ");
        return LineExpression().Replace(text, "\n\n").Trim();
    }

    [GeneratedRegex(@"<(script|style|noscript|svg)\b.*?</\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptExpression();

    [GeneratedRegex(@"<a\b[^>]*?\bhref\s*=\s*([""'])(.*?)\1[^>]*>(.*?)</a>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex LinkExpression();

    [GeneratedRegex(@"<h[1-6]\b[^>]*>(.*?)</h[1-6]>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex HeadingExpression();

    [GeneratedRegex(@"<(b|strong)\b[^>]*>(.*?)</\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex BoldExpression();

    [GeneratedRegex(@"https?://[^\s""'<>“”]+", RegexOptions.IgnoreCase)]
    private static partial Regex AddressExpression();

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
