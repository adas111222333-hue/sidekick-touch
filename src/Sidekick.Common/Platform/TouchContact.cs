namespace Sidekick.Common.Platform;

/// <summary>
/// A finger, or a pressed mouse, on one of the floating windows.
/// </summary>
/// <param name="Phase">What it just did.</param>
/// <param name="Id">Tells several fingers apart. Stays the same until the finger is lifted.</param>
/// <param name="X">Where it is, in screen pixels.</param>
/// <param name="Y">Where it is, in screen pixels.</param>
public readonly record struct TouchContact(TouchPhase Phase, int Id, double X, double Y);
