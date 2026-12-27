using Microsoft.Extensions.Logging;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Import;

namespace Sidekick.Builds.Storage;

/// <summary>
/// Keeps every guide in a file of its own in the "guides" folder.
/// </summary>
internal sealed class BuildLibrary(BuildsOptions options, ILogger<BuildLibrary> logger) : IBuildLibrary
{
    private readonly SemaphoreSlim gate = new(1, 1);

    private volatile IReadOnlyList<BuildGuide> guides = [];

    private bool isLoaded;

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public IReadOnlyList<BuildGuide> Guides => guides;

    private string Folder => Path.Combine(options.DataFolder, "guides");

    /// <inheritdoc/>
    public async Task LoadAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (isLoaded) return;

            var result = new List<BuildGuide>();
            if (Directory.Exists(Folder))
            {
                foreach (var file in Directory.EnumerateFiles(Folder, "*.json"))
                {
                    try
                    {
                        if (await JsonFile.ReadAsync<BuildGuide>(file) is { Id.Length: > 0, Stages.Count: > 0 } guide)
                        {
                            // Saved before the app knew such stages.
                            result.Add(guide with
                            {
                                Stages = GuideFinisher.MarkOptional(guide.Stages),
                            });
                        }
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                    {
                        logger.LogWarning(e, "[Builds] The guide {File} could not be read.", file);
                    }
                }
            }

            guides = Sort(result);
            isLoaded = true;
        }
        finally
        {
            gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc/>
    public BuildGuide? Find(string? guideId) => guideId == null ? null : guides.FirstOrDefault(x => x.Id == guideId);

    /// <inheritdoc/>
    public async Task SaveAsync(BuildGuide guide)
    {
        await LoadAsync();
        await gate.WaitAsync();
        try
        {
            await JsonFile.WriteAsync(GetPath(guide.Id), guide);
            guides = Sort(guides.Where(x => x.Id != guide.Id).Append(guide));
        }
        finally
        {
            gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(string guideId)
    {
        await LoadAsync();
        await gate.WaitAsync();
        try
        {
            File.Delete(GetPath(guideId));
            guides = guides.Where(x => x.Id != guideId).ToList();
        }
        finally
        {
            gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private string GetPath(string guideId) => Path.Combine(Folder, JsonFile.SafeName(guideId) + ".json");

    private static IReadOnlyList<BuildGuide> Sort(IEnumerable<BuildGuide> guides) => guides.OrderByDescending(x => x.ImportedAt).ToList();
}
