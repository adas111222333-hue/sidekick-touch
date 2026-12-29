namespace Sidekick.Common.Ui.Views;

/// <summary>
/// Remembers which page the player had open, to go on there after a look at the game.
/// </summary>
public sealed class LastPage
{
    /// <summary>
    /// The page for someone who had none open yet.
    /// </summary>
    public const string Start = "/now";

    /// <summary>
    /// Pages nobody wants to come back to: a price check is over when it is closed, and the settings were only changed for something else.
    /// </summary>
    private static readonly string[] Detours = ["/item", "/settings", "/help", "/setup", "/update", "/initialize", "/empty", "/development", "/build-help", "/not-found"];

    private volatile string page = Start;

    private volatile string shown = Start;

    /// <summary>
    /// Gets the last page that is worth coming back to.
    /// </summary>
    public string Page => page;

    /// <summary>
    /// Gets the last page of all, also a price check.
    /// </summary>
    public string Shown => shown;

    /// <summary>
    /// Gets a value indicating whether what was shown last is a page to come back to.
    /// </summary>
    public bool IsAtPage => page == shown;

    /// <summary>
    /// Remembers a page.
    /// </summary>
    /// <param name="path">Its path.</param>
    public void Visit(string path)
    {
        shown = path;
        if (path.Length > 1 && !Detours.Any(x => IsBelow(path, x))) page = path;
    }

    /// <summary>
    /// Whether a path is a page or something below it.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="parent">The page.</param>
    public static bool IsBelow(string path, string parent) => path == parent || path.StartsWith($"{parent}/", StringComparison.Ordinal);
}
