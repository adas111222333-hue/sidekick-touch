using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using Sidekick.Common.Notices;
using Sidekick.Common.Platform.Sounds;
using Sidekick.Common.Settings;

namespace Sidekick.Common.Platform.Linux.Sounds;

/// <summary>
/// Plays the sounds of messages with a small program that the desktop already has. The sounds are part of this library and are written into a folder
/// that is gone after a restart of the computer.
/// </summary>
/// <param name="settingsService">Knows how loud.</param>
/// <param name="logger">The logger.</param>
[SupportedOSPlatform(PlatformNames.Linux)]
public sealed class LinuxNoticeSound(ISettingsService settingsService, ILogger<LinuxNoticeSound> logger) : INoticeSound
{
    /// <summary>
    /// The programs, the best first, with what they need before the name of the file.
    /// </summary>
    private static readonly (string Program, string[] Arguments)[] Players =
    [
        ("pw-play", []),
        ("paplay", []),
        ("pw-cat", ["--playback"]),
        ("aplay", ["--quiet"]),
        ("canberra-gtk-play", ["--file"]),
    ];

    /// <summary>
    /// Several messages at once are one sound.
    /// </summary>
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(1200);

    /// <summary>
    /// A sound that is still playing after this time is stuck, for example without any speakers.
    /// </summary>
    private static readonly TimeSpan LongestTime = TimeSpan.FromSeconds(5);

    private readonly Lazy<(string Program, string[] Arguments)?> player = new(() => Players.Where(x => PathHelper.IsAvailable(x.Program)).Select(x => ((string, string[])?)x).FirstOrDefault());

    private readonly ConcurrentDictionary<string, string> files = [];

    private long playedAt;

    /// <inheritdoc/>
    public bool IsAvailable => player.Value != null;

    /// <inheritdoc/>
    public void Play(NoticeKind kind)
    {
        var last = Interlocked.Read(ref playedAt);
        if (player.Value is not { } found || (last != 0 && Stopwatch.GetElapsedTime(last) < Pause)) return;

        Interlocked.Exchange(ref playedAt, Stopwatch.GetTimestamp());
        _ = Task.Run(() => PlayAsync(found.Program, found.Arguments, kind == NoticeKind.Money ? "money" : "soft"));
    }

    private async Task PlayAsync(string program, string[] arguments, string name)
    {
        try
        {
            var volume = await settingsService.GetIntAsync(SettingKeys.NoticeVolume);
            if (volume <= 0) return;

            using var process = Process.Start(XdgOpen.CreateStartInfo(program, [.. arguments, GetFile(name, volume)]));
            if (process == null) return;

            using var timeout = new CancellationTokenSource(LongestTime);
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill();
            }
        }
        catch (Exception e)
        {
            // A message without its sound is still a message.
            logger.LogWarning(e, "[Notices] The sound could not be played with {Program}.", program);
        }
    }

    /// <summary>
    /// Gets a file with the sound, as loud as asked for.
    /// </summary>
    private string GetFile(string name, int volume)
    {
        var key = $"{name}-{volume}";
        if (files.TryGetValue(key, out var known) && File.Exists(known)) return known;

        // Only the player can write there, unlike in the folder for temporary files.
        var runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        var folder = Path.Combine(string.IsNullOrEmpty(runtime) ? SidekickPaths.GetDataFilePath("sounds") : runtime, "sidekick-sounds");
        Directory.CreateDirectory(folder);
        using var stream = typeof(WaveVolume).Assembly.GetManifestResourceStream($"Sidekick.Sounds.{name}.wav") ?? throw new FileNotFoundException($"There is no sound {name}.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var path = Path.Combine(folder, $"{key}.wav");
        File.WriteAllBytes(path, WaveVolume.Change(memory.ToArray(), volume));
        files[key] = path;
        return path;
    }
}
