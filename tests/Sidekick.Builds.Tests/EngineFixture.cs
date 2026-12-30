using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Engine;
using Sidekick.Builds.Games;
using Sidekick.Builds.Import;
using Sidekick.Builds.Storage;

namespace Sidekick.Builds.Tests;

/// <summary>
/// The real engine. It is far too big for the repository, so tests with it only run where SIDEKICK_ENGINE says the folder that
/// scripts/build-engine.sh made. The script in it is always the one of the sources.
/// </summary>
internal sealed class EngineFixture : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("sidekick-engine-").FullName;

    private EngineFixture(string source, ILogger<DamageEngine>? logger)
    {
        foreach (var name in (string[])["luajit", "src", "lua"]) File.CreateSymbolicLink(Path.Combine(folder, name), Path.Combine(source, name));
        File.Copy(GetScript(), Path.Combine(folder, "engine.lua"));

        var options = new BuildsOptions
        {
            DataFolder = Path.Combine(folder, "data"),
            HomeFolder = folder,
        };
        Tracker = new CharacterTracker(options, new GameFolders(options), Fakes.GameData, Fakes.Campaign, NullLogger<CharacterTracker>.Instance);
        var parser = new PobParser(Fakes.GameData, Fakes.Campaign, new RewardMatcher(Fakes.Campaign));
        Library = new BuildLibrary(options, NullLogger<BuildLibrary>.Instance);
        Engine = new DamageEngine(new EngineFiles(folder), Tracker, parser, Fakes.GameData, Fakes.Campaign, Library, logger ?? NullLogger<DamageEngine>.Instance);
    }

    public CharacterTracker Tracker { get; }

    public BuildLibrary Library { get; }

    public DamageEngine Engine { get; }

    /// <summary>Starts it, or gets null where there is none.</summary>
    public static EngineFixture? Create(ILogger<DamageEngine>? logger = null) => Environment.GetEnvironmentVariable("SIDEKICK_ENGINE") is { Length: > 0 } source ? new EngineFixture(source, logger) : null;

    public void Dispose()
    {
        Engine.Dispose();
        Tracker.Dispose();
        Directory.Delete(folder, true);
    }

    private static string GetScript([CallerFilePath] string path = "") => Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "src", "Sidekick.Builds", "Engine", "engine.lua");
}
