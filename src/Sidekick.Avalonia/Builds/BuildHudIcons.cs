using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Data;
using Sidekick.Modules.Builds.Art;

namespace Sidekick.Avalonia.Builds;

/// <summary>
/// The pictures of gems and passives for the panel in the game. They are the same ones the build page shows, but the panel is no
/// page, so it has to read them itself. That happens in the background, the panel shows a step without its picture until then.
/// </summary>
/// <param name="art">Loads pictures of gems.</param>
/// <param name="gameData">Knows which picture a gem has.</param>
/// <param name="environment">Knows where the files of the pages are.</param>
/// <param name="logger">The logger.</param>
public sealed class BuildHudIcons(GameArtCache art, IBuildGameData gameData, IWebHostEnvironment environment, ILogger<BuildHudIcons> logger)
{
    private const string TreeFolder = "_content/Sidekick.Common.Ui/images/passive-tree/";

    /// <summary>
    /// Enough for a small picture on a screen with double scaling.
    /// </summary>
    private const int GemSize = 80;

    /// <summary>
    /// How long to wait after a picture could not be loaded, like without internet.
    /// </summary>
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(3);

    private readonly ConcurrentDictionary<string, IImage> images = new();

    private readonly ConcurrentDictionary<string, DateTime> attempts = new();

    /// <summary>
    /// One at a time, since the sheet of the passives is big while it is open.
    /// </summary>
    private readonly SemaphoreSlim gate = new(1, 1);

    private Dictionary<int, PixelRect>? places;

    /// <summary>
    /// Raised when a picture is ready. Not on the UI thread.
    /// </summary>
    public event Action? Loaded;

    /// <summary>
    /// Gets the picture of a step. Starts to load it when it isn't there yet.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <returns>The picture, or null when the step has none, or none yet.</returns>
    public IImage? Get(NextStep step)
    {
        var name = step.NodeIds.Count > 0 ? $"passive:{step.NodeIds[^1]}" : gameData.FindGem(step.GemId)?.Art;
        if (name == null)
        {
            return null;
        }

        if (images.TryGetValue(name, out var image))
        {
            return image;
        }

        var now = DateTime.UtcNow;
        if (!attempts.TryGetValue(name, out var last) || now - last > RetryAfter)
        {
            attempts[name] = now;
            _ = Task.Run(() => LoadAsync(name, step.NodeIds.Count > 0 ? step.NodeIds[^1] : null));
        }

        return null;
    }

    private async Task LoadAsync(string name, int? passive)
    {
        await gate.WaitAsync();
        try
        {
            if ((passive is { } id ? LoadPassive(id) : await LoadGemAsync(name)) is not { } image)
            {
                return;
            }

            images[name] = image;
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "[Builds] The picture {Name} for the panel could not be read.", name);
            return;
        }
        finally
        {
            gate.Release();
        }

        Loaded?.Invoke();
    }

    private async Task<Bitmap?> LoadGemAsync(string name)
    {
        if (await art.GetAsync(name) is not { } path)
        {
            return null;
        }

        await using var file = File.OpenRead(path);
        return Bitmap.DecodeToWidth(file, GemSize);
    }

    /// <summary>
    /// Cuts the icon out of the sheet of the tree. The sheet isn't kept, it needs 24 MB in memory and the steps rarely change.
    /// </summary>
    private Bitmap? LoadPassive(int id)
    {
        places ??= ReadPlaces();
        var file = environment.WebRootFileProvider.GetFileInfo(TreeFolder + "icons.webp");
        if (!file.Exists || !places.TryGetValue(id, out var place))
        {
            return null;
        }

        using var stream = file.CreateReadStream();
        using var sheet = new Bitmap(stream);
        var stride = place.Width * 4;
        var pixels = Marshal.AllocHGlobal(stride * place.Height);
        try
        {
            sheet.CopyPixels(place, pixels, stride * place.Height, stride);
            return new Bitmap(sheet.Format ?? PixelFormat.Bgra8888, sheet.AlphaFormat ?? AlphaFormat.Premul, pixels, place.Size, new Vector(96, 96), stride);
        }
        finally
        {
            Marshal.FreeHGlobal(pixels);
        }
    }

    /// <summary>
    /// Where the icon of each passive is on the sheet. The file is made by .touch/build-data/tree_art.py.
    /// </summary>
    private Dictionary<int, PixelRect> ReadPlaces()
    {
        // The order of the values of a passive in the file.
        const int IdIndex = 0;
        const int IconIndex = 4;

        var file = environment.WebRootFileProvider.GetFileInfo(TreeFolder + "tree.json");
        if (!file.Exists)
        {
            return [];
        }

        using var stream = file.CreateReadStream();
        using var tree = JsonDocument.Parse(stream);
        var icons = tree.RootElement.GetProperty("icons").EnumerateArray()
            .Select(x => new PixelRect(x[0].GetInt32(), x[1].GetInt32(), x[2].GetInt32(), x[3].GetInt32()))
            .ToList();
        return tree.RootElement.GetProperty("nodes").EnumerateArray()
            .Select(x => (Id: x[IdIndex].GetInt32(), Icon: x[IconIndex].GetInt32()))
            .Where(x => x.Icon >= 0 && x.Icon < icons.Count)
            .ToDictionary(x => x.Id, x => icons[x.Icon]);
    }
}
