using System.Globalization;
using System.Text.RegularExpressions;

namespace Sidekick.Builds.Characters;

/// <summary>
/// Reads single lines of the game's log. Ids and technical lines are the same in every language. Level ups are recognized by their shape:
/// a name, the class in brackets and a number at the end. Deaths are only found in English.
/// </summary>
internal static partial class LogLineParser
{
    /// <summary>Reads a line, or returns null when it doesn't matter.</summary>
    /// <param name="line">The line.</param>
    public static LogEvent? Parse(string line)
    {
        // Most lines are about graphics and sound. This cheap check keeps the start fast with a big log.
        if (line.Length < 30 || line[4] != '/' || !line.Contains(" Client ", StringComparison.Ordinal)) return null;

        var match = LineExpression().Match(line);
        if (!match.Success) return null;

        var text = match.Groups["text"].Value.TrimEnd();
        if (text.Length == 0) return null;

        var time = DateTime.TryParseExact(match.Groups["time"].ValueSpan, "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var parsed) ? new DateTimeOffset(parsed) : DateTimeOffset.MinValue;

        // Messages of the game itself start with a colon. Chat never does, so nobody can write a fake level up in the chat.
        if (text.StartsWith(": ", StringComparison.Ordinal)) return ParseMessage(text[2..].Trim(), time);

        if (text.StartsWith("Generating level ", StringComparison.Ordinal))
        {
            var area = AreaExpression().Match(text);
            return area.Success ? new LogEvent(LogEventKind.Area, time, "", area.Groups["id"].Value, Level: ToInt(area.Groups["level"])) : null;
        }

        if (text.StartsWith("[SCENE] Set Source [", StringComparison.Ordinal))
        {
            var name = text[20..].TrimEnd(']');

            // "(null)" and "(unknown)" stand for a loading screen.
            return name.Length == 0 || name[0] == '(' ? null : new LogEvent(LogEventKind.AreaName, time, name);
        }

        if (text.StartsWith("Successfully ", StringComparison.Ordinal))
        {
            var passive = PassiveExpression().Match(text);
            if (!passive.Success) return null;

            return new LogEvent(passive.Groups["un"].Success ? LogEventKind.PassiveRefunded : LogEventKind.PassiveTaken, time, passive.Groups["name"].Value.Trim(), passive.Groups["id"].Value);
        }

        return text.Contains("login.pathofexile", StringComparison.Ordinal) ? new LogEvent(LogEventKind.Login, time, "") : null;
    }

    private static LogEvent? ParseMessage(string text, DateTimeOffset time)
    {
        var match = LevelExpression().Match(text);
        if (match.Success && ToInt(match.Groups["level"]) is > 0 and <= 100 and var level) return new LogEvent(LogEventKind.LevelUp, time, match.Groups["name"].Value, ClassName: match.Groups["class"].Value.Trim(), Level: level);

        match = DeathExpression().Match(text);
        if (match.Success) return new LogEvent(LogEventKind.Death, time, match.Groups["name"].Value);

        match = PlayerExpression().Match(text);
        if (match.Success) return new LogEvent(LogEventKind.OtherPlayer, time, match.Groups["name"].Value);

        return text.Length == 0 ? null : new LogEvent(LogEventKind.Message, time, text);
    }

    private static int ToInt(Group group) => int.TryParse(group.ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : 0;

    [GeneratedRegex(@"^(?<time>\d{4}/\d\d/\d\d \d\d:\d\d:\d\d) \d+ \S+ \[\w+ Client \d+\] ?(?<text>.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex LineExpression();

    [GeneratedRegex("^Generating level (?<level>\\d+) area \"(?<id>[^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex AreaExpression();

    [GeneratedRegex(@"^Successfully (?<un>un)?allocated passive skill id: (?<id>[^\s,]+), name: (?<name>.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex PassiveExpression();

    // Names have no spaces. Japanese and Korean use other brackets, no space before them, and words after the number.
    [GeneratedRegex(@"^(?<name>[^\s()（）:]+) ?[(（](?<class>[^()（）]+)[)）]\D*(?<level>\d{1,3})\D{0,24}$", RegexOptions.CultureInvariant)]
    private static partial Regex LevelExpression();

    [GeneratedRegex(@"^(?<name>\S+) has (?:been slain|committed suicide)\.?$", RegexOptions.CultureInvariant)]
    private static partial Regex DeathExpression();

    [GeneratedRegex(@"^(?<name>\S+) has (?:joined|left) the area\.?$", RegexOptions.CultureInvariant)]
    private static partial Regex PlayerExpression();
}
