using System.IO.Compression;
using Microsoft.Extensions.Logging;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Import;

/// <summary>
/// Picks the right reader for what the player gives, and puts the result in words.
/// </summary>
internal sealed class GuideImporter(
    WebLoader web,
    MobalyticsParser mobalytics,
    BuildFileParser buildFiles,
    PobParser pob,
    GuideFinisher finisher,
    ILogger<GuideImporter> logger) : IGuideImporter
{
    /// <summary>Files that are bigger are no builds.</summary>
    private const long MaxFileSize = 32 * 1024 * 1024;

    /// <inheritdoc/>
    public string PageScript => MobalyticsPageScript.Text;

    /// <inheritdoc/>
    public string BrowseUrl => MobalyticsUrl.Browse;

    /// <inheritdoc/>
    public PastedTextKind Detect(string? text) => TextDetector.Detect(text);

    /// <inheritdoc/>
    public bool IsGuideUrl(string? url) => MobalyticsUrl.IsGuide(url);

    /// <inheritdoc/>
    public Task<GuideImportResult> ImportAsync(string text, CancellationToken cancellationToken = default) => GuardAsync(async () =>
    {
        switch (Detect(text))
        {
            case PastedTextKind.MobalyticsGuideUrl:
                return await ImportMobalyticsAsync(MobalyticsUrl.Normalize(TextDetector.GetUrl(text)!), cancellationToken);

            case PastedTextKind.MobalyticsPage:
                return ImportPage("", text);

            case PastedTextKind.PathOfBuildingUrl:
                var url = TextDetector.GetUrl(text)!;
                var (code, status) = await LoadCodeAsync(url, cancellationToken);
                return code == null ? Fail(status, GetSiteMessage(status, url), url) : ImportCode(code, url);

            case PastedTextKind.PathOfBuildingCode:
                return ImportCode(text, null);

            case PastedTextKind.BuildFile:
                return Finish(buildFiles.Parse([(null, text)]));

            case PastedTextKind.FilePath:
                return await ImportFilesAsync([TextDetector.GetPath(text)], cancellationToken);

            case PastedTextKind.MobalyticsOtherUrl:
                return Fail(ImportStatus.NeedsBrowser, "This page isn't a single build. Open it, tap the build you want, then import it.", TextDetector.GetUrl(text));

            default:
                return Fail(ImportStatus.NotSupported, GetNotSupportedMessage(text));
        }
    });

    /// <inheritdoc/>
    public GuideImportResult ImportPage(string url, string content)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(content)) return Fail(ImportStatus.NoGuideOnPage, "The page isn't loaded yet. Wait a moment, then try again.", url);

            var (guide, status) = mobalytics.Parse(url, content);
            return status switch
            {
                ImportStatus.Success => Finish(guide),
                ImportStatus.NeedsReload => Fail(status, "Reload the page once, then import it again.", url),
                ImportStatus.NoGuideOnPage => Fail(status, "There is no build on this page. Open a build guide, wait until it is loaded, then try again.", url),
                _ => Fail(ImportStatus.Failed, "The build on this page could not be read. The site may have changed. Its Build Planner Export (.build files) works too.", url),
            };
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Builds] The page {Url} could not be read.", url);
            return Fail(ImportStatus.Failed, "The build on this page could not be read. The site may have changed. Its Build Planner Export (.build files) works too.", url);
        }
    }

    /// <inheritdoc/>
    public Task<GuideImportResult> ImportFilesAsync(IReadOnlyList<string> paths, CancellationToken cancellationToken = default) => GuardAsync(async () =>
    {
        var builds = new List<(string? Name, string Content)>();
        GuideImportResult? other = null;
        foreach (var path in paths)
        {
            var info = new FileInfo(path);
            if (!info.Exists) return Fail(ImportStatus.NotFound, $"The file {Path.GetFileName(path)} was not found.");
            if (info.Length > MaxFileSize) return Fail(ImportStatus.NotSupported, $"The file {info.Name} is too big to be a build.");

            if (info.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
            {
                builds.AddRange(await ReadZipAsync(path, cancellationToken));
                continue;
            }

            var content = await File.ReadAllTextAsync(path, cancellationToken);
            if (BuildFileParser.IsBuildFile(content))
            {
                builds.Add((info.Name, content));
            }
            else if (Detect(content) is not PastedTextKind.FilePath)
            {
                other ??= await ImportAsync(content, cancellationToken);
            }
        }

        if (builds.Count > 0) return Finish(buildFiles.Parse(builds));

        return other ?? Fail(ImportStatus.NotSupported, "There is no build in this file. Use .build files, a zip with them, or a Path of Building code.");
    });

    /// <inheritdoc/>
    public async Task<CharacterImportResult> ImportCharacterAsync(string text, CancellationToken cancellationToken = default)
    {
        try
        {
            var kind = Detect(text);
            string? url = null;
            if (kind == PastedTextKind.FilePath)
            {
                var path = TextDetector.GetPath(text);
                if (new FileInfo(path).Length > MaxFileSize) return FailCharacter(ImportStatus.NotSupported, "This file is too big to be a character.");

                text = await File.ReadAllTextAsync(path, cancellationToken);
                kind = Detect(text);
            }

            if (kind == PastedTextKind.PathOfBuildingUrl)
            {
                url = TextDetector.GetUrl(text)!;
                var (code, status) = await LoadCodeAsync(url, cancellationToken);
                if (code == null) return FailCharacter(status, GetSiteMessage(status, url), url);

                text = code;
                kind = PastedTextKind.PathOfBuildingCode;
            }

            if (kind == PastedTextKind.PathOfExile1) return FailCharacter(ImportStatus.NotSupported, "This character is from the first Path of Exile.");
            if (kind != PastedTextKind.PathOfBuildingCode) return FailCharacter(ImportStatus.NotSupported, "Paste a Path of Building 2 code of your character, or a link to one (pobb.in, poe.ninja/poe2/pob).");
            if (PobCode.Decode(text) is not { } root) return FailCharacter(ImportStatus.Failed, "This code is damaged. Copy it again, all of it.", url);
            if (PobParser.IsFirstGame(root)) return FailCharacter(ImportStatus.NotSupported, "This character is from the first Path of Exile.", url);

            var character = pob.ParseCharacter(root);
            return new CharacterImportResult(ImportStatus.Success, character, $"Imported your level {character.Level} {character.Ascendancy ?? character.ClassName ?? "character"}.", url);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "[Builds] A character could not be imported.");
            return FailCharacter(ImportStatus.Failed, "The character could not be read.");
        }
    }

    private async Task<GuideImportResult> ImportMobalyticsAsync(string url, CancellationToken cancellationToken)
    {
        var (content, status) = await web.LoadAsync(url, cancellationToken);
        if (content == null) return Fail(status, GetSiteMessage(status, url), url);

        var result = ImportPage(url, content);

        // A page without the data is mostly one that loads it later with scripts, which only a browser does.
        return result.Status is ImportStatus.NoGuideOnPage ? Fail(ImportStatus.NeedsBrowser, GetSiteMessage(ImportStatus.NeedsBrowser, url), url) : result;
    }

    private async Task<(string? Code, ImportStatus Status)> LoadCodeAsync(string url, CancellationToken cancellationToken)
    {
        var (content, status) = await web.LoadAsync(PobCode.GetRawUrl(url)!, cancellationToken);
        return (string.IsNullOrWhiteSpace(content) ? null : content, content == null ? status : string.IsNullOrWhiteSpace(content) ? ImportStatus.NotFound : ImportStatus.Success);
    }

    private GuideImportResult ImportCode(string code, string? url)
    {
        if (PobCode.Decode(code) is not { } root) return Fail(ImportStatus.Failed, "This Path of Building code is damaged. Copy it again, all of it.", url);
        if (PobParser.IsFirstGame(root)) return Fail(ImportStatus.NotSupported, "This build is for the first Path of Exile.", url);

        return Finish(pob.ParseGuide(root, url, code.Trim().StartsWith('<') ? null : code.Trim()));
    }

    private GuideImportResult Finish(BuildGuide? guide)
    {
        if (guide == null || guide.Stages.Count == 0) return Fail(ImportStatus.NotSupported, "There is no build in it.");
        if (guide.Stages.All(x => x.Skills.Count + x.Passives.Count + x.AscendancyPassives.Count + x.Gear.Count == 0)) return Fail(ImportStatus.NotSupported, "The build is empty: it has no skills, passives or gear.");

        guide = finisher.Finish(guide);
        var stages = guide.Stages.Count == 1 ? "1 stage" : $"{guide.Stages.Count} stages";
        return new GuideImportResult(ImportStatus.Success, guide, guide.Warnings.Count == 0 ? $"Imported {guide.Name} with {stages}." : $"Imported {guide.Name} with {stages}. Some parts are missing.", guide.Url);
    }

    private static async Task<List<(string? Name, string Content)>> ReadZipAsync(string path, CancellationToken cancellationToken)
    {
        var result = new List<(string? Name, string Content)>();
        await using var zip = await ZipFile.OpenReadAsync(path, cancellationToken);
        foreach (var entry in zip.Entries.Where(x => x.Name.EndsWith(".build", StringComparison.OrdinalIgnoreCase) || x.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).Take(60))
        {
            // The size in a zip can be a lie, so count while reading.
            using var reader = new StreamReader(await entry.OpenAsync(cancellationToken));
            var buffer = new char[4 * 1024 * 1024];
            var length = await reader.ReadBlockAsync(buffer, cancellationToken);
            if (length < buffer.Length) result.Add((entry.Name, new string(buffer, 0, length)));
        }

        return result;
    }

    private async Task<GuideImportResult> GuardAsync(Func<Task<GuideImportResult>> import)
    {
        try
        {
            return await import();
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "[Builds] An import failed.");
            return Fail(ImportStatus.Failed, e is IOException or UnauthorizedAccessException or InvalidDataException ? "The file could not be read." : "The build could not be read.");
        }
    }

    private static string GetSiteMessage(ImportStatus status, string url)
    {
        var host = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : "The site";
        return status switch
        {
            ImportStatus.NeedsBrowser => $"{host} only answers a real browser. Open the page here, then import it.",
            ImportStatus.NotFound => "This build doesn't exist any more, or the link is not complete.",
            _ => $"{host} could not be reached. Check your connection and try again.",
        };
    }

    private string GetNotSupportedMessage(string text) => Detect(text) switch
    {
        PastedTextKind.Empty => "Paste a link to a build first.",
        PastedTextKind.Item => "This is an item, not a build.",
        PastedTextKind.PathOfExile1 => "This build is for the first Path of Exile.",
        PastedTextKind.UnsupportedUrl => "This site isn't supported. Use a Mobalytics build, a pobb.in link, a Path of Building code or .build files.",
        _ => "This is not a build. Use a link to a Mobalytics build, a pobb.in link, a Path of Building code or .build files.",
    };

    private static GuideImportResult Fail(ImportStatus status, string message, string? url = null) => new(status, null, message, url);

    private static CharacterImportResult FailCharacter(ImportStatus status, string message, string? url = null) => new(status, null, message, url);
}
