using Avalonia;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// Puts the real mouse where the player aims, while the sheet keeps the touches away from the game. The game then shows the
/// item under it, like it does for a mouse.
/// </summary>
public class TouchAim(ITouchPlatform platform, TouchSheetWindow sheet)
{
    /// <summary>
    /// How far the crosshair is above the finger once it slides, in device independent units, so the finger doesn't hide it.
    /// </summary>
    private const double LiftDistance = 58;

    /// <summary>
    /// How far the finger slides before the crosshair starts to rise, and until it is all the way up.
    /// </summary>
    private const double LiftStart = 12;

    private const double LiftEnd = 50;

    /// <summary>
    /// How often the mouse enters the game anew, and how far from the target.
    /// </summary>
    private const int MaximumEntries = 6;

    private const int EntryDistance = 8;

    /// <summary>
    /// After this many failures in a row, the place of the mouse can't be known, like in a game that runs without X11. It
    /// enters the game once per move then, and is trusted to be there.
    /// </summary>
    private const int MaximumFailures = 3;

    /// <summary>
    /// How much around the target the mouse gets through while no finger is on the sheet. Just enough for the steps of the mouse: a tap
    /// that lands in there is a click in the game.
    /// </summary>
    private const int SmallestRadius = 5;

    private int failures;

    /// <summary>
    /// The time the desktop needs to pass a mouse move on.
    /// </summary>
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(18);

    /// <summary>
    /// Returns what a finger aims at. A tap aims at the finger itself. While it slides, the crosshair rises above it.
    /// </summary>
    /// <param name="finger">Where the finger is.</param>
    /// <param name="slid">The farthest the finger was from where it landed.</param>
    /// <param name="height">The height of the screen.</param>
    public static Point GetTarget(Point finger, double slid, double height)
    {
        var lift = LiftDistance * Math.Clamp((slid - LiftStart) / (LiftEnd - LiftStart), 0, 1);

        // Less near the bottom, or the crosshair could not reach it.
        lift *= Math.Clamp((height - finger.Y) / (LiftDistance * 2), 0, 1);
        return finger.WithY(Math.Max(0, finger.Y - lift));
    }

    /// <summary>
    /// Moves the mouse to a place and lets the game see it there.
    /// </summary>
    /// <param name="target">The place in screen pixels.</param>
    /// <param name="radius">How much around it the mouse gets through to the game while a finger is down, in screen pixels.</param>
    /// <param name="isFingerDown">Whether a finger is down on one of Sidekick's windows. The desktop gives them all other fingers, too.</param>
    /// <param name="desktop">The area of all screens together, in the same pixels.</param>
    /// <returns>Whether the game saw the mouse there. False when it is worth another try.</returns>
    public async Task<bool> PointAtAsync(PixelPoint target, int radius, Func<bool> isFingerDown, TouchArea desktop)
    {
        var wasDown = isFingerDown();
        OpenHole();
        if (await MoveToAsync(target, desktop))
        {
            failures = 0;
            return true;
        }

        // While the game is played with a controller, it hides the mouse and holds it in place. It only lets go when the mouse
        // leaves it, so the mouse goes to the target on top of the sheet, and enters the game there. Each time, the game sees
        // the mouse in a new place, until it switches to the mouse and lets it move freely.
        var isBlind = failures >= MaximumFailures;
        for (var attempt = 0; attempt < (isBlind ? 1 : MaximumEntries); attempt++)
        {
            sheet.OpenHole(null);
            if (wasDown && !isFingerDown())
            {
                // The next tap can follow right away, and must not find a hole.
                return false;
            }

            var entry = target.X + (attempt % 2 == 0 ? -EntryDistance : EntryDistance);
            platform.MovePointer(entry - 3, target.Y, desktop);
            await Task.Delay(Step);
            platform.MovePointer(entry, target.Y, desktop);
            await Task.Delay(Step);
            OpenHole();
            if (await MoveToAsync(target, desktop))
            {
                failures = 0;
                return true;
            }
        }

        failures++;
        return isBlind;

        void OpenHole()
        {
            var around = isFingerDown() ? radius : SmallestRadius;
            sheet.OpenHole(new TouchArea(target.X - around, target.Y - around, around * 2, around * 2));
        }
    }

    /// <returns>Whether the game saw the mouse move. A mouse it holds in place can be at the target already.</returns>
    private async Task<bool> MoveToAsync(PixelPoint target, TouchArea desktop)
    {
        // Two different places, since a mouse that is already there would not move.
        var next = target.WithX(target.X + 3);
        platform.MovePointer(next.X, next.Y, desktop);
        await Task.Delay(Step);
        var hasMoved = IsAt(next);
        platform.MovePointer(target.X, target.Y, desktop);
        await Task.Delay(Step);
        return hasMoved && IsAt(target);
    }

    private bool IsAt(PixelPoint target) => platform.GetPointer() is not { } pointer || (Math.Abs(pointer.X - target.X) <= 1 && Math.Abs(pointer.Y - target.Y) <= 1);
}
