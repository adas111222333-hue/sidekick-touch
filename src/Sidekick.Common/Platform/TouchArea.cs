namespace Sidekick.Common.Platform;

/// <summary>
/// A rectangle in screen pixels.
/// </summary>
public readonly record struct TouchArea(int X, int Y, int Width, int Height)
{
    /// <summary>
    /// Gets the first pixel to the right of the area.
    /// </summary>
    public int Right => X + Width;

    /// <summary>
    /// Gets the first pixel below the area.
    /// </summary>
    public int Bottom => Y + Height;

    /// <summary>
    /// Gets a value indicating whether the area has no pixels.
    /// </summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>
    /// Returns whether a point is inside the area.
    /// </summary>
    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;

    /// <summary>
    /// Returns the parts of this area around a hole: above, below, left and right of it. Parts without pixels are left out.
    /// </summary>
    public IReadOnlyList<TouchArea> Around(TouchArea hole)
    {
        var left = Math.Clamp(hole.X, X, Right);
        var top = Math.Clamp(hole.Y, Y, Bottom);
        var right = Math.Clamp(hole.Right, left, Right);
        var bottom = Math.Clamp(hole.Bottom, top, Bottom);

        TouchArea[] parts =
        [
            new(X, Y, Width, top - Y),
            new(X, bottom, Width, Bottom - bottom),
            new(X, top, left - X, bottom - top),
            new(right, top, Right - right, bottom - top),
        ];
        return [.. parts.Where(part => !part.IsEmpty)];
    }
}
