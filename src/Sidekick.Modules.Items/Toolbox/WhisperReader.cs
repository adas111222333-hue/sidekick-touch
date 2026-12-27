using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Sidekick.Builds.Characters;

namespace Sidekick.Modules.Items.Toolbox;

/// <summary>
/// Finds the last private messages in the log the game writes.
/// </summary>
/// <param name="tracker">Knows where the log is.</param>
/// <param name="logger">The logger.</param>
public sealed partial class WhisperReader(ICharacterTracker tracker, ILogger<WhisperReader> logger)
{
    /// <summary>
    /// How much of the end of the log is read. It is about an evening of playing, and older messages don't need an answer.
    /// </summary>
    private const int MostBytes = 2 * 1024 * 1024;

    /// <summary>
    /// Reads the last message of each of the last players, the newest first.
    /// </summary>
    /// <param name="count">How many players.</param>
    public Task<IReadOnlyList<Whisper>> ReadAsync(int count) => Task.Run(() => Read(count));

    /// <summary>
    /// Does the same right away, for code that is on a thread of its own already.
    /// </summary>
    /// <param name="count">How many players.</param>
    public IReadOnlyList<Whisper> Read(int count)
    {
        try
        {
            var path = tracker.Status.LogPath ?? tracker.FindLogFiles().FirstOrDefault();
            return path == null ? [] : Parse(ReadEnd(path), count);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(e, "[Tools] The log of the game could not be read.");
            return [];
        }
    }

    /// <summary>
    /// Finds the messages in lines of the log.
    /// </summary>
    /// <param name="log">The lines.</param>
    /// <param name="count">How many players.</param>
    internal static IReadOnlyList<Whisper> Parse(string log, int count) =>
    [
        .. WhisperRegex().Matches(log).Reverse().Select(match => new Whisper(
            match.Groups["name"].Value,
            match.Groups["message"].Value.Trim(),
            DateTime.TryParseExact(match.Groups["time"].Value, "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var time) ? new DateTimeOffset(time) : DateTimeOffset.MinValue)).DistinctBy(x => x.Name).Take(count),
    ];

    private static string ReadEnd(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        stream.Seek(-Math.Min(stream.Length, MostBytes), SeekOrigin.End);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// The line starts with the time and some numbers, and the tag of a guild can be in front of the name.
    /// </summary>
    [GeneratedRegex(@"^(?<time>\d{4}/\d\d/\d\d \d\d:\d\d:\d\d) [^\]\n]*\] @From (?:<[^>\n]*> ?)?(?<name>[^\s:]+): (?<message>[^\r\n]*)", RegexOptions.Multiline)]
    private static partial Regex WhisperRegex();
}
