namespace Sidekick.Builds.Engine;

/// <summary>
/// Where the engine is. The package has it in a folder next to the app, made by scripts/build-engine.sh.
/// </summary>
/// <param name="Folder">The folder.</param>
public sealed record EngineFiles(string Folder)
{
    /// <summary>The program that runs it.</summary>
    public string Program => Path.Combine(Folder, "luajit");

    /// <summary>The script that answers the questions.</summary>
    public string Script => Path.Combine(Folder, "engine.lua");

    /// <summary>The files of Path of Building.</summary>
    public string Source => Path.Combine(Folder, "src");

    /// <summary>Where it looks for libraries.</summary>
    public string LuaPath => string.Join(';', Path.Combine(Folder, "lua", "?.lua"), Path.Combine(Folder, "lua", "?", "init.lua"), Path.Combine(Source, "?.lua"));

    /// <summary>True when everything is there.</summary>
    public bool Exist => OperatingSystem.IsLinux() && File.Exists(Program) && File.Exists(Script) && File.Exists(Path.Combine(Source, "Launch.lua"));

    /// <summary>Gets the folder of the package.</summary>
    public static EngineFiles Default { get; } = new(Path.Combine(AppContext.BaseDirectory, "engine"));
}
