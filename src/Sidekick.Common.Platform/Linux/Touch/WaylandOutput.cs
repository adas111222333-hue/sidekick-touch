namespace Sidekick.Common.Platform.Linux.Touch;

/// <summary>
/// A screen as the Wayland desktop describes it. Its place and size are in the units of the desktop, which are bigger than
/// pixels when the desktop is scaled.
/// </summary>
internal sealed class WaylandOutput
{
    /// <summary>
    /// Gets the number the desktop announced the screen with.
    /// </summary>
    public required uint Name { get; init; }

    /// <summary>
    /// Gets the id of the screen object.
    /// </summary>
    public required uint Id { get; init; }

    /// <summary>
    /// Gets or sets a value indicating whether the desktop was asked for the place and size.
    /// </summary>
    public bool IsDescribed { get; set; }

    /// <summary>
    /// Gets or sets the place and size.
    /// </summary>
    public TouchArea Area { get; set; }
}
