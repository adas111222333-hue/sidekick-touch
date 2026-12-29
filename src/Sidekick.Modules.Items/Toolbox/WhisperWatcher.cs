using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Sidekick.Builds.Characters;
using Sidekick.Common.Initialization;
using Sidekick.Common.Notices;

namespace Sidekick.Modules.Items.Toolbox;

/// <summary>
/// Says when somebody wants to buy something. The game only makes a small line in the chat of it, which is easy to miss in a fight.
/// </summary>
/// <param name="tracker">Knows where the log of the game is.</param>
/// <param name="notices">Tells the player.</param>
/// <param name="logger">The logger.</param>
public sealed partial class WhisperWatcher(ICharacterTracker tracker, NoticeBoard notices, ILogger<WhisperWatcher> logger) : IInitializableService, IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The game writes little in a few seconds. More than this is an old part of the log.
    /// </summary>
    private const int MostBytes = 256 * 1024;

    private readonly CancellationTokenSource cancellation = new();

    private string? path;

    private long position;

    private bool isStarted;

    /// <inheritdoc/>
    public Task Initialize()
    {
        if (isStarted) return Task.CompletedTask;

        isStarted = true;
        _ = Task.Run(FollowAsync);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Makes a message out of what a buyer wrote.
    /// </summary>
    /// <param name="whisper">What was written.</param>
    /// <returns>The message, or null when it is about something else.</returns>
    internal static Notice? Create(Whisper whisper) => OfferRegex().Match(whisper.Message) is { Success: true } match
        ? new Notice(NoticeKind.Money, $"{whisper.Name} wants to buy", match.Groups["price"] is { Success: true } price ? $"{match.Groups["item"].Value} for {price.Value}" : match.Groups["item"].Value, "/tools/chat")
        : null;

    private async Task FollowAsync()
    {
        try
        {
            using var timer = new PeriodicTimer(Interval);
            while (await timer.WaitForNextTickAsync(cancellation.Token)) await ReadAsync();
        }
        catch (OperationCanceledException)
        {
            // Sidekick closes.
        }
    }

    private async Task ReadAsync()
    {
        try
        {
            if (tracker.Status.LogPath is not { } current || !File.Exists(current)) return;

            await using var stream = new FileStream(current, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (current != path || stream.Length < position)
            {
                (path, position) = (current, stream.Length);
                return;
            }

            if (stream.Length == position) return;

            stream.Seek(Math.Max(position, stream.Length - MostBytes), SeekOrigin.Begin);
            var bytes = new byte[stream.Length - stream.Position];
            await stream.ReadExactlyAsync(bytes, cancellation.Token);

            // The last line can still be on its way.
            var end = Array.LastIndexOf(bytes, (byte)'\n') + 1;
            position = stream.Length - (bytes.Length - end);
            foreach (var whisper in WhisperReader.Parse(Encoding.UTF8.GetString(bytes, 0, end), int.MaxValue).Reverse())
            {
                if (Create(whisper) is { } notice) notices.Add(notice);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogDebug(e, "[Tools] The log of the game could not be read.");
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        cancellation.Cancel();
        cancellation.Dispose();
    }

    /// <summary>
    /// The messages the trade site writes for a buyer.
    /// </summary>
    [GeneratedRegex(@"\blike to buy your (?<item>.+?)(?: (?:listed )?for (?:my )?(?<price>\d[^(]*?))? in \S", RegexOptions.IgnoreCase)]
    private static partial Regex OfferRegex();
}
