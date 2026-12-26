using Avalonia.Threading;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// Hands the touches the desktop caught to the floating window under the finger.
/// </summary>
public static class TouchRouter
{
    /// <summary>
    /// Keeps these fingers apart from the ones that reach a window through Avalonia.
    /// </summary>
    private const int FirstId = 1_000_000;

    /// <summary>
    /// The shown windows, the topmost last.
    /// </summary>
    private static readonly List<FloatingWindow> Windows = [];

    /// <summary>
    /// The window each finger landed on. It gets the rest of the touch, wherever the finger goes.
    /// </summary>
    private static readonly Dictionary<int, FloatingWindow> Fingers = [];

    private static ITouchPlatform? source;

    /// <summary>
    /// Gets the touches that no floating window wants, for the page below them. Returns false when it doesn't want them either.
    /// </summary>
    public static event Func<TouchContact, bool>? PageTouched;

    private static readonly HashSet<int> PageFingers = [];

    /// <summary>
    /// Puts a window above the others.
    /// </summary>
    public static void Raise(FloatingWindow window, ITouchPlatform platform)
    {
        if (source != platform)
        {
            source = platform;
            platform.Touched += contact => Dispatcher.UIThread.Post(() => Route(contact), DispatcherPriority.Input);
        }

        Windows.Remove(window);
        Windows.Add(window);
    }

    /// <summary>
    /// Forgets a hidden window, and lets go of the fingers on it.
    /// </summary>
    public static void Remove(FloatingWindow window)
    {
        Windows.Remove(window);
        foreach (var id in Fingers.Where(finger => finger.Value == window).Select(finger => finger.Key).ToList())
        {
            Fingers.Remove(id);
            window.Handle(new TouchContact(TouchPhase.Cancel, id, 0, 0));
        }
    }

    private static void Route(TouchContact contact)
    {
        contact = contact with { Id = contact.Id + FirstId };
        if (contact.Phase == TouchPhase.Down
            && Windows.LastOrDefault(window => window.HitArea.Contains((int)contact.X, (int)contact.Y)) is { } target)
        {
            Fingers[contact.Id] = target;
        }
        else if (contact.Phase == TouchPhase.Down && PageTouched?.Invoke(contact) == true)
        {
            PageFingers.Add(contact.Id);
            return;
        }

        if (PageFingers.Contains(contact.Id))
        {
            PageTouched?.Invoke(contact);
            if (contact.Phase is TouchPhase.Up or TouchPhase.Cancel)
            {
                PageFingers.Remove(contact.Id);
            }

            return;
        }

        if (!Fingers.TryGetValue(contact.Id, out var window))
        {
            return;
        }

        if (contact.Phase is TouchPhase.Up or TouchPhase.Cancel)
        {
            Fingers.Remove(contact.Id);
        }

        window.Handle(contact);
    }
}
