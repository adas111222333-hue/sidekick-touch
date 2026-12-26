using System.Text;

namespace Sidekick.Builds.Characters;

/// <summary>
/// Reads new lines of the game's log. The game keeps the file open and writes to it, and it can be hundreds of megabytes big.
/// </summary>
/// <param name="path">The log file.</param>
internal sealed class LogReader(string path)
{
    /// <summary>
    /// How much is read of a log that was never read before. It covers many weeks of playing, and takes a second or two.
    /// </summary>
    internal const long MaxHistory = 400L * 1024 * 1024;

    private const int ChunkSize = 1024 * 1024;

    private const int AnchorSize = 48;

    /// <summary>The parts of the lines that matter. Checking them first is much faster than reading every line.</summary>
    private static readonly string[] Marks = ["] : ", "Generating level ", "[SCENE] Set Source", "] Successfully ", "login.pathofexile"];

    /// <summary>The file.</summary>
    public string Path { get; } = path;

    /// <summary>How far it was read, always at the start of a line.</summary>
    public long Position { get; private set; }

    /// <summary>The last bytes before <see cref="Position"/>, to notice when the file was replaced.</summary>
    public string? Anchor { get; private set; }

    /// <summary>Goes on where an earlier reader stopped, when it is still the same file.</summary>
    /// <param name="position">The position.</param>
    /// <param name="anchor">The bytes before it.</param>
    public bool TryResume(long position, string? anchor)
    {
        if (position <= 0 || anchor == null) return false;

        try
        {
            using var stream = Open();
            if (stream.Length < position || ReadAnchor(stream, position) != anchor) return false;

            Position = position;
            Anchor = anchor;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Reads all lines since the last call.</summary>
    /// <param name="handle">Gets every line that could matter.</param>
    /// <param name="cancellationToken">Stops between two parts of the file.</param>
    /// <returns>False when there was nothing new.</returns>
    public bool Read(Action<string> handle, CancellationToken cancellationToken = default)
    {
        using var stream = Open();
        var length = stream.Length;

        // The player deleted the log, or a tool cleaned it: start at the beginning of the new one.
        if (length < Position) Position = 0;
        if (length == Position) return false;

        if (Position == 0 && length > MaxHistory) Position = length - MaxHistory;
        stream.Position = Position;

        var buffer = new byte[ChunkSize];
        var filled = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            var count = stream.Read(buffer, filled, buffer.Length - filled);
            if (count == 0) break;

            filled += count;
            var end = Array.LastIndexOf(buffer, (byte)'\n', filled - 1) + 1;
            if (end == 0)
            {
                // Half a line, the rest comes later. A line that is longer than the whole buffer isn't one of ours.
                if (filled < buffer.Length) continue;

                Position += filled;
                filled = 0;
                continue;
            }

            Handle(Encoding.UTF8.GetString(buffer, 0, end), handle);
            Position += end;
            filled -= end;
            Buffer.BlockCopy(buffer, end, buffer, 0, filled);
        }

        Anchor = ReadAnchor(stream, Position);
        return true;
    }

    private static void Handle(string text, Action<string> handle)
    {
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            if (line.Length < 30) continue;

            foreach (var mark in Marks)
            {
                if (line.IndexOf(mark, StringComparison.Ordinal) < 0) continue;

                handle(line.ToString());
                break;
            }
        }
    }

    private static string ReadAnchor(FileStream stream, long position)
    {
        var size = (int)Math.Min(AnchorSize, position);
        var bytes = new byte[size];
        stream.Position = position - size;
        stream.ReadExactly(bytes);
        return Convert.ToBase64String(bytes);
    }

    private FileStream Open() => new(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan);
}
