namespace Sidekick.Modules.Builds;

/// <summary>
/// Remembers where the player was in the build pages, to be there again after a look at the game.
/// </summary>
public sealed class BuildPlace
{
    private readonly Dictionary<string, double> scrolls = [];

    /// <summary>
    /// The address of the last page, or null at the start.
    /// </summary>
    public string? Page { get; private set; }

    /// <summary>
    /// The part of the passive tree that was shown, or null to show what comes next.
    /// </summary>
    public TreeView? Tree { get; set; }

    /// <summary>
    /// The passive that was selected in the tree.
    /// </summary>
    public int? Passive { get; set; }

    /// <summary>
    /// Whether the tree had all the room, without the list.
    /// </summary>
    public bool IsTreeWide { get; set; }

    /// <summary>
    /// Remembers the page that is shown.
    /// </summary>
    /// <param name="page">Its address.</param>
    public void Visit(string page) => Page = page;

    /// <summary>
    /// Remembers how far a page is scrolled.
    /// </summary>
    /// <param name="page">Its address.</param>
    /// <param name="top">The distance from its top.</param>
    public void SetScroll(string page, double top) => scrolls[page] = top;

    /// <summary>
    /// Gets how far a page was scrolled.
    /// </summary>
    /// <param name="page">Its address.</param>
    public double GetScroll(string page) => scrolls.GetValueOrDefault(page);

    /// <summary>
    /// A part of the passive tree.
    /// </summary>
    /// <param name="X">The place in the middle.</param>
    /// <param name="Y">The place in the middle.</param>
    /// <param name="Scale">How close it is.</param>
    public sealed record TreeView(double X, double Y, double Scale);
}
