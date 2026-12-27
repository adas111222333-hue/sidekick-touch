using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Sidekick.Builds.Import;

/// <summary>
/// Path of Building codes: the build as XML, compressed and written as letters. And the sites that keep them.
/// </summary>
internal static partial class PobCode
{
    /// <summary>A real build is far below this. It stops a harmful code from filling the memory.</summary>
    private const int MaxSize = 24 * 1024 * 1024;

    /// <summary>
    /// Sites with a public address for the plain code, which Path of Building itself imports from as well. {0} is the id of the build.
    /// </summary>
    private static readonly (Regex Link, string Raw)[] Sites =
    [
        (PobbinExpression(), "https://pobb.in/pob/{0}"),
        (Poe2DbExpression(), "https://poe2db.tw/pob/{0}/raw"),
        (PobCodesExpression(), "https://api.pob.codes/{0}/raw"),
        (MaxrollExpression(), "https://maxroll.gg/poe2/api/pob/{0}"),
        (PastebinExpression(), "https://pastebin.com/raw/{0}"),
    ];

    /// <summary>The address of the plain code for a link, or null when the site isn't known.</summary>
    /// <param name="url">The link.</param>
    public static string? GetRawUrl(string url)
    {
        foreach (var (link, raw) in Sites)
        {
            if (link.Match(url.Trim()) is { Success: true } match) return string.Format(System.Globalization.CultureInfo.InvariantCulture, raw, match.Groups[1].Value);
        }

        return null;
    }

    /// <summary>True when a text could be a code. Only <see cref="Decode"/> knows for sure.</summary>
    /// <param name="text">The text.</param>
    public static bool LooksLikeCode(string text)
    {
        // Compressed data always starts with the same bits, which are "eN" (or rarely "eA", "eJ") as letters.
        text = text.Trim();
        return text.Length >= 60 && text.StartsWith('e') && CodeExpression().IsMatch(text);
    }

    /// <summary>Reads a code, or the XML itself.</summary>
    /// <param name="text">The code.</param>
    /// <returns>The root of the XML, or null when it isn't a code.</returns>
    public static XElement? Decode(string text)
    {
        text = text.Trim();
        try
        {
            if (text.StartsWith('<')) return ParseXml(text);

            var letters = SpaceExpression().Replace(text, "").Replace('-', '+').Replace('_', '/').TrimEnd('=');
            if (letters.Length < 20) return null;

            var bytes = Convert.FromBase64String(letters + new string('=', (4 - letters.Length % 4) % 4));
            using var stream = new ZLibStream(new MemoryStream(bytes), CompressionMode.Decompress);
            using var result = new MemoryStream();
            var buffer = new byte[81920];
            for (int count; (count = stream.Read(buffer)) > 0;)
            {
                result.Write(buffer, 0, count);
                if (result.Length > MaxSize) return null;
            }

            return ParseXml(Encoding.UTF8.GetString(result.ToArray()));
        }
        catch (Exception e) when (e is FormatException or InvalidDataException or XmlException or IOException)
        {
            return null;
        }
    }

    /// <summary>Writes a build as a code.</summary>
    /// <param name="root">The root of the XML.</param>
    public static string Encode(XElement root)
    {
        using var result = new MemoryStream();
        using (var stream = new ZLibStream(result, CompressionLevel.SmallestSize))
        {
            stream.Write(Encoding.UTF8.GetBytes(root.ToString(SaveOptions.DisableFormatting)));
        }

        return Convert.ToBase64String(result.ToArray()).Replace('+', '-').Replace('/', '_');
    }

    private static XElement? ParseXml(string xml)
    {
        using var reader = XmlReader.Create(new StringReader(xml.TrimStart('\uFEFF')), new XmlReaderSettings
        {
            // No files or web pages may be loaded by a build.
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            CheckCharacters = false,
        });
        return XDocument.Load(reader).Root is { } root && root.Name.LocalName.StartsWith("PathOfBuilding", StringComparison.Ordinal) ? root : null;
    }

    [GeneratedRegex(@"^(?:https?://)?pobb\.in/(?:pob/)?((?:u/[\w%.~-]+/)?[\w-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex PobbinExpression();

    [GeneratedRegex(@"^(?:https?://)?poe2db\.tw/(?:[a-z]{2}/)?pob/([\w-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex Poe2DbExpression();

    [GeneratedRegex(@"^(?:https?://)?pob\.codes/b/([\w-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex PobCodesExpression();

    [GeneratedRegex(@"^(?:https?://)?maxroll\.gg/poe2/pob/([\w-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex MaxrollExpression();

    [GeneratedRegex(@"^(?:https?://)?pastebin\.com/(?:raw/)?(\w+)", RegexOptions.IgnoreCase)]
    private static partial Regex PastebinExpression();

    [GeneratedRegex(@"^[A-Za-z0-9+/_\-\s]+=*$")]
    private static partial Regex CodeExpression();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpaceExpression();
}
