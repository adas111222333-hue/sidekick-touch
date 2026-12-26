namespace Sidekick.Common.Platform.Linux.Touch;

/// <summary>
/// Converts between the pixels X11 windows are placed with and the units of the Wayland desktop.
/// </summary>
/// <param name="Pixels">All screens together, in pixels.</param>
/// <param name="Units">All screens together, in units of the desktop.</param>
/// <remarks>
/// Not marked with <c>[SupportedOSPlatform]</c> on purpose, so it can be tested on the Windows CI.
/// </remarks>
internal readonly record struct WaylandTouchMap(TouchArea Pixels, TouchArea Units)
{
    private double Scale => (double)Pixels.Width / Units.Width;

    /// <summary>
    /// Gets a value indicating whether there is anything to convert with.
    /// </summary>
    public bool IsUsable => !Pixels.IsEmpty && !Units.IsEmpty;

    /// <summary>
    /// Returns the area that holds all the given ones.
    /// </summary>
    public static TouchArea Join(IReadOnlyCollection<TouchArea> areas)
    {
        if (areas.Count == 0)
        {
            return default;
        }

        var left = areas.Min(area => area.X);
        var top = areas.Min(area => area.Y);
        return new TouchArea(left, top, areas.Max(area => area.Right) - left, areas.Max(area => area.Bottom) - top);
    }

    /// <summary>
    /// Converts pixels to units, rounded so that no pixel is left out.
    /// </summary>
    public TouchArea ToUnits(TouchArea pixels)
    {
        // A tiny bit less than the exact value, so 100.0000001 isn't rounded up to 101.
        const double tolerance = 0.001;
        var left = (int)Math.Floor((pixels.X - Pixels.X) / Scale + tolerance);
        var top = (int)Math.Floor((pixels.Y - Pixels.Y) / Scale + tolerance);
        var right = (int)Math.Ceiling((pixels.Right - Pixels.X) / Scale - tolerance);
        var bottom = (int)Math.Ceiling((pixels.Bottom - Pixels.Y) / Scale - tolerance);
        return new TouchArea(Units.X + left, Units.Y + top, Math.Max(1, right - left), Math.Max(1, bottom - top));
    }

    /// <summary>
    /// Converts a point in units to pixels.
    /// </summary>
    public (double X, double Y) ToPixels(double x, double y) => (Pixels.X + (x - Units.X) * Scale, Pixels.Y + (y - Units.Y) * Scale);
}
