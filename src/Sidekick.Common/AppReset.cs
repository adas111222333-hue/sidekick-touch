namespace Sidekick.Common;

/// <summary>
/// Starts over with empty files. Nothing is deleted: the old files go into a folder of their own. That happens at the next start, because a
/// running app would write the old ones again.
/// </summary>
public static class AppReset
{
    private const string Everything = "everything";

    private const string Builds = "builds";

    /// <summary>
    /// The files of the build helper.
    /// </summary>
    private static readonly string[] BuildFiles = ["builds", "build-opening", "build-simple", "full-set.json", "deals.json"];

    /// <summary>
    /// Settings and what the app remembers. The log and the pictures of the game stay, they are the same after a reset.
    /// </summary>
    private static readonly string[] OtherFiles = ["sidekick.db", "sidekick.db-wal", "sidekick.db-shm", "recent-items.json", "SidekickCache"];

    private static string RequestPath => SidekickPaths.GetDataFilePath("reset-request");

    /// <summary>
    /// Asks for a reset at the next start.
    /// </summary>
    /// <param name="isEverything">Whether the settings go too, and not only builds and characters.</param>
    public static void Request(bool isEverything) => File.WriteAllText(RequestPath, isEverything ? Everything : Builds);

    /// <summary>
    /// Does what was asked for. Has to run before anything opens the files.
    /// </summary>
    public static void Apply()
    {
        try
        {
            if (!File.Exists(RequestPath)) return;

            var isEverything = File.ReadAllText(RequestPath).Trim() == Everything;

            // First, so that a file that can't be moved doesn't lead to a reset at each start.
            File.Delete(RequestPath);
            var backup = SidekickPaths.GetDataFilePath($"backup-{DateTime.Now:yyyyMMdd-HHmmss}");
            Directory.CreateDirectory(backup);
            foreach (var name in isEverything ? BuildFiles.Concat(OtherFiles) : BuildFiles) Move(SidekickPaths.GetDataFilePath(name), Path.Combine(backup, name));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The app has to start all the same. There is no log yet at this time.
        }
    }

    private static void Move(string path, string target)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Move(path, target);
            else if (File.Exists(path)) File.Move(path, target);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The others can still go.
        }
    }
}
