namespace Sidekick.Builds.Planner;

/// <summary>
/// A folder the game reads .build files from.
/// </summary>
/// <param name="Path">The full path.</param>
/// <param name="Name">Where the game is from, e.g. "Steam".</param>
/// <param name="Exists">True when the folder is there already. Else it is made when writing.</param>
public sealed record PlannerFolder(string Path, string Name, bool Exists);
