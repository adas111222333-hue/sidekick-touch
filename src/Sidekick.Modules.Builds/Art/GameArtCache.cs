using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Sidekick.Common;

namespace Sidekick.Modules.Builds.Art;

/// <summary>
/// Loads pictures of items and gems the first time they are shown, and keeps them on the disk.
/// </summary>
/// <param name="httpClientFactory">Creates the client for the downloads.</param>
/// <param name="logger">The logger.</param>
public sealed partial class GameArtCache(IHttpClientFactory httpClientFactory, ILogger<GameArtCache> logger) : IDisposable
{
    /// <summary>
    /// A community project that exports the data of the game with its pictures, made for tools like this one.
    /// </summary>
    private const string Source = "https://repoe-fork.github.io/poe2/";

    private const string FileType = ".webp";

    private const int MaximumSize = 4 * 1024 * 1024;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    /// <summary>
    /// How long to wait after a failed download, so a page without internet doesn't try each picture over and over.
    /// </summary>
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(2);

    private readonly string folder = SidekickPaths.GetDataFilePath("art");

    private readonly ConcurrentDictionary<string, Lazy<Task<string?>>> downloads = new();

    private readonly ConcurrentDictionary<string, DateTime> failures = new();

    private readonly SemaphoreSlim slots = new(6);

    /// <summary>
    /// Finds a picture, and downloads it when it isn't there yet.
    /// </summary>
    /// <param name="art">The picture in the game's files without the ending, e.g. "Art/2DItems/Rings/Basetypes/RubyRing".</param>
    /// <returns>The path of the file, or null when there is no such picture or no connection.</returns>
    public async Task<string?> GetAsync(string art)
    {
        // The name comes from an address, so it must not lead anywhere else.
        if (!ArtExpression().IsMatch(art) || art.Contains("..", StringComparison.Ordinal))
        {
            return null;
        }

        var path = Path.Combine(folder, art + FileType);
        if (File.Exists(path))
        {
            return path;
        }

        if (failures.TryGetValue(art, out var failedAt) && DateTime.UtcNow - failedAt < RetryAfter)
        {
            return null;
        }

        // The same picture is often on a page more than once.
        var download = downloads.GetOrAdd(art, _ => new Lazy<Task<string?>>(() => DownloadAsync(art, path)));
        try
        {
            return await download.Value;
        }
        finally
        {
            downloads.TryRemove(art, out _);
        }
    }

    private async Task<string?> DownloadAsync(string art, string path)
    {
        await slots.WaitAsync();
        try
        {
            using var client = httpClientFactory.CreateClient();
            client.Timeout = Timeout;
            client.MaxResponseContentBufferSize = MaximumSize;
            using var response = await client.GetAsync(Source + Uri.EscapeDataString(art).Replace("%2F", "/") + FileType);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                // It won't be there in two minutes either.
                failures[art] = DateTime.UtcNow.AddDays(1);
                return null;
            }

            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsByteArrayAsync();
            if (!IsPicture(content))
            {
                // The Wi-Fi of a hotel answers everything with its own page until somebody signs in.
                failures[art] = DateTime.UtcNow;
                logger.LogWarning("[Builds] The answer for the picture {Art} is no picture.", art);
                return null;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            // Half a picture would stay forever.
            var temporary = $"{path}.{Guid.NewGuid():N}";
            await File.WriteAllBytesAsync(temporary, content);
            File.Move(temporary, path, true);
            failures.TryRemove(art, out _);
            return path;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException)
        {
            failures[art] = DateTime.UtcNow;
            logger.LogWarning("[Builds] The picture {Art} could not be loaded: {Message}", art, e.Message);
            return null;
        }
        finally
        {
            slots.Release();
        }
    }

    private static bool IsPicture(ReadOnlySpan<byte> content) => content.Length > 12 && content[..4].SequenceEqual("RIFF"u8) && content[8..12].SequenceEqual("WEBP"u8);

    /// <inheritdoc/>
    public void Dispose() => slots.Dispose();

    [GeneratedRegex(@"^Art/(2DItems|2DArt/SkillIcons)/[\w '\-./]+$")]
    private static partial Regex ArtExpression();
}
