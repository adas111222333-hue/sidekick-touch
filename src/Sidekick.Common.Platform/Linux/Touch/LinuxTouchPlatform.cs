using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using SharpHook;
using SharpHook.Simulation;
using Sidekick.Common.Platform.Linux.Wayland;
using Sidekick.Common.Platform.Linux.X11;

namespace Sidekick.Common.Platform.Linux.Touch;

/// <summary>
/// Floating windows through X11 (XWayland on Wayland sessions), and a mouse and keyboard through uinput. Without access to
/// uinput, the pointer moves through X11 instead, which KDE asks a permission for.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
public sealed class LinuxTouchPlatform(X11Connection x11, KWinFocusWatcher kwin, KdeShortcuts shortcuts, ILogger<LinuxTouchPlatform> logger) : ITouchPlatform, IDisposable
{
    /// <summary>
    /// How long the desktop gets to notice a new device. Events sent before are lost.
    /// </summary>
    private static readonly TimeSpan DeviceStartTime = TimeSpan.FromMilliseconds(800);

    /// <summary>
    /// The pause between two steps of a pointer move or a key press, so the game sees each of them in a frame of its own.
    /// </summary>
    private static readonly TimeSpan StepDelay = TimeSpan.FromMilliseconds(30);

    private readonly Lock sync = new();

    private VirtualInputDevice? mouse;

    private VirtualInputDevice? keyboard;

    private long createdAt;

    /// <summary>
    /// When the mouse or the keyboard was needed the last time.
    /// </summary>
    private long usedAt;

    /// <summary>
    /// How long the mouse and the keyboard stay after that. The desktop still has to pass on what they did.
    /// </summary>
    private static readonly TimeSpan RestDelay = TimeSpan.FromSeconds(2);

    private bool hasFailed;

    private IEventSimulator? fallback;

    private int touchCopies;

    private WaylandTouchCatcher? catcher;

    private bool hasTriedCatcher;

    /// <summary>
    /// The floating windows, and whether touches go through them to the catcher.
    /// </summary>
    private readonly ConcurrentDictionary<nint, bool> floating = [];

    /// <inheritdoc/>
    public event Action<TouchContact>? Touched;

    /// <inheritdoc/>
    public event Action<double, double, double>? Scrolled;

    /// <inheritdoc/>
    public bool HasVirtualInput => (mouse != null && keyboard != null) || (!hasFailed && VirtualInputDevice.IsAllowed);

    /// <inheritdoc/>
    public bool HasTouchscreen => Touchscreens.IsConnected();

    /// <inheritdoc/>
    public bool IsTouchCopyActive => Volatile.Read(ref touchCopies) > 0 && HasVirtualInput;

    /// <inheritdoc/>
    public void Prepare()
    {
        lock (sync)
        {
            usedAt = Stopwatch.GetTimestamp();
            if ((mouse != null && keyboard != null) || hasFailed)
            {
                return;
            }

            if (!VirtualInputDevice.IsAllowed)
            {
                hasFailed = true;
                logger.LogWarning("[Touch] No access to uinput, the pointer moves through the desktop instead. KDE asks for a permission the first time.");
                return;
            }

            try
            {
                mouse = VirtualInputDevice.CreateMouse();
                keyboard = VirtualInputDevice.CreateKeyboard();
                createdAt = Stopwatch.GetTimestamp();
                logger.LogDebug("[Touch] Plugged the virtual mouse and keyboard in.");
            }
            catch (Exception e)
            {
                hasFailed = true;
                mouse?.Dispose();
                mouse = null;
                keyboard = null;
                logger.LogWarning(e, "[Touch] Could not create the virtual mouse and keyboard.");
            }
        }
    }

    /// <inheritdoc/>
    public async Task PrepareAsync()
    {
        Prepare();
        var wait = DeviceStartTime - Stopwatch.GetElapsedTime(createdAt);
        if (mouse != null && wait > TimeSpan.Zero)
        {
            await Task.Delay(wait);
        }
    }

    /// <inheritdoc/>
    public void Rest()
    {
        lock (sync)
        {
            if (mouse == null || IsTouchCopyActive || Stopwatch.GetElapsedTime(usedAt) < RestDelay)
            {
                return;
            }

            mouse.Dispose();
            keyboard?.Dispose();
            mouse = null;
            keyboard = null;
            logger.LogDebug("[Touch] Pulled the virtual mouse and keyboard out.");
        }
    }

    /// <inheritdoc/>
    public void Float(nint handle, string? handleDescriptor)
    {
        if (handleDescriptor == "XID")
        {
            x11.SetOverrideRedirect(handle);
        }
    }

    /// <inheritdoc/>
    public void CatchTouches(nint handle, string? handleDescriptor, TouchArea? area, TouchArea allScreens)
    {
        if (handleDescriptor != "XID")
        {
            return;
        }

        lock (sync)
        {
            if (!hasTriedCatcher && WaylandSession.Display is { } display)
            {
                hasTriedCatcher = true;
                var created = new WaylandTouchCatcher(logger);
                try
                {
                    created.Touched += contact => Touched?.Invoke(contact);
                    created.Scrolled += (x, y, steps) => Scrolled?.Invoke(x, y, steps);
                    created.ReadyChanged += UpdateClickThrough;
                    created.Start(display);
                    catcher = created;
                }
                catch (Exception e)
                {
                    created.Dispose();
                    logger.LogWarning(e, "[Touch] Could not connect to the desktop, touches come through X11.");
                }
            }
        }

        catcher?.Catch(handle, area, allScreens);
        floating.TryAdd(handle, false);
        UpdateClickThrough();
    }

    /// <inheritdoc/>
    public void LetThrough(nint handle, string? handleDescriptor)
    {
        if (handleDescriptor != "XID")
        {
            return;
        }

        // Not one of those that change together with the catcher, which only lets the mouse through while it catches the touches itself.
        floating.TryRemove(handle, out _);
        x11.SetClickThrough(handle, true);
    }

    /// <inheritdoc/>
    public void CatchPageTouches(nint handle, string? handleDescriptor, TouchArea? area, TouchArea allScreens)
    {
        if (handleDescriptor == "XID")
        {
            catcher?.Catch(handle, area, allScreens);
        }
    }

    /// <inheritdoc/>
    public bool CanCatchTouches => catcher is { IsReady: true };

    /// <inheritdoc/>
    public void OpenHole(nint handle, TouchArea? hole) => catcher?.OpenHole(handle, hole);

    /// <inheritdoc/>
    public (int X, int Y)? GetPointer() => x11.GetPointer();

    /// <inheritdoc/>
    public void MovePointer(int x, int y, TouchArea desktop)
    {
        Prepare();
        if (mouse is { } device)
        {
            device.Move(ToAxis(x, desktop.X, desktop.Width), ToAxis(y, desktop.Y, desktop.Height));
            return;
        }

        fallback ??= EventSimulator.Create("Sidekick Touch");
        fallback.SimulateMouseMovement((short)x, (short)y);
    }

    /// <summary>
    /// While touches are caught, the floating windows let them through.
    /// </summary>
    private void UpdateClickThrough()
    {
        var isCaught = catcher is { IsReady: true };
        foreach (var (window, isClickThrough) in floating)
        {
            if (isClickThrough != isCaught && floating.TryUpdate(window, isCaught, isClickThrough))
            {
                x11.SetClickThrough(window, isCaught);
            }
        }
    }

    /// <inheritdoc/>
    public void Raise(nint handle, string? handleDescriptor)
    {
        if (handleDescriptor == "XID")
        {
            x11.RaiseWindow(handle);
        }
    }

    /// <inheritdoc/>
    public void Activate(nint handle, string? handleDescriptor)
    {
        if (handleDescriptor == "XID")
        {
            x11.ActivateWindow(handle);
        }
    }

    /// <summary>
    /// The class of the game's window while it is away.
    /// </summary>
    private string? hiddenClass;

    /// <inheritdoc/>
    public nint FocusedWindow => x11.ActiveWindow;

    /// <inheritdoc/>
    public async Task<bool> HideGameAsync()
    {
        // The game has the focus, so either way to ask for the window gives its class.
        var windowClass = kwin.ActiveWindow?.WindowClass;
        if (string.IsNullOrEmpty(windowClass))
        {
            (_, windowClass) = x11.GetWindowClass(x11.ActiveWindow);
        }

        if (!KWinScript.IsAvailable || string.IsNullOrEmpty(windowClass))
        {
            return false;
        }

        try
        {
            hiddenClass = windowClass;
            await KWinGameHider.HideAsync(windowClass);
            return true;
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "[Touch] KDE could not put the game away.");
            return false;
        }
    }

    /// <inheritdoc/>
    public Task ReturnGameAsync() => KWinGameHider.ReturnAsync(hiddenClass ?? string.Empty);

    /// <inheritdoc/>
    public async Task TidyAfterGameAsync()
    {
        if (!KWinScript.IsAvailable)
        {
            return;
        }

        try
        {
            await KWinGameHider.ReturnAsync(string.Empty);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "[Touch] Could not put the desktop in order.");
        }
    }

    /// <inheritdoc/>
    public nint MinimizeFocusedWindow()
    {
        var window = x11.ActiveWindow;
        if (window != 0)
        {
            x11.MinimizeWindow(window);
        }

        return window;
    }

    /// <inheritdoc/>
    public void ShowDesktop(bool isShown) => x11.ShowDesktop(isShown);

    /// <inheritdoc/>
    public bool HasWindow(nint window) => x11.GetWindowClass(window) is not (null, null);

    /// <inheritdoc/>
    public void FocusContent(nint handle, string? handleDescriptor)
    {
        if (handleDescriptor == "XID")
        {
            x11.FocusEmbeddedWindow(handle);
        }
    }

    /// <inheritdoc/>
    public async Task MovePointerAsync(int x, int y, TouchArea desktop)
    {
        // The last step ends on the target, and the one before next to it: a game that already had the pointer at this very
        // place would otherwise see no movement, and not refresh what is under it.
        var nextTo = x + 4 < desktop.Right ? x + 4 : x - 4;
        await MoveOnceAsync(nextTo, y, desktop);
        await Task.Delay(StepDelay);
        await MoveOnceAsync(x, y, desktop);
    }

    private async Task MoveOnceAsync(int x, int y, TouchArea desktop)
    {
        await PrepareAsync();
        MovePointer(x, y, desktop);
    }

    /// <summary>
    /// Converts a pixel to the range of the mouse axes, aiming at the middle of the pixel.
    /// </summary>
    internal static int ToAxis(int pixel, int start, int length)
    {
        if (length <= 0)
        {
            return 0;
        }

        var position = (pixel - start + 0.5) / length;
        return (int)Math.Round(Math.Clamp(position, 0, 1) * VirtualInputDevice.AxisMaximum);
    }

    /// <inheritdoc/>
    public IDisposable BeginTouchCopy()
    {
        Interlocked.Increment(ref touchCopies);
        return new TouchCopy(this);
    }

    /// <inheritdoc/>
    public bool TryPressKeys(string stroke)
    {
        if (!IsTouchCopyActive || keyboard is not { } device)
        {
            return false;
        }

        ushort[]? keys = stroke switch
        {
            "Ctrl+C" => [UInput.KeyLeftCtrl, UInput.KeyC],
            "Ctrl+Alt+C" => [UInput.KeyLeftCtrl, UInput.KeyLeftAlt, UInput.KeyC],
            _ => null,
        };
        if (keys == null)
        {
            return false;
        }

        usedAt = Stopwatch.GetTimestamp();
        try
        {
            foreach (var key in keys)
            {
                device.Key(key, isDown: true);
                Thread.Sleep(StepDelay);
            }
        }
        finally
        {
            // Whatever happens, Ctrl must not stay down: a click with it sells an item.
            foreach (var key in keys.Reverse())
            {
                device.Key(key, isDown: false);
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public async Task PauseHotkeysAsync(bool isPaused)
    {
        try
        {
            await shortcuts.PauseAsync(isPaused);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "[Touch] Could not {Action} the hotkeys.", isPaused ? "pause" : "resume");
        }
    }

    /// <inheritdoc/>
    public void SetKey(ushort keyCode, bool isDown)
    {
        Prepare();
        if (keyboard is { } device)
        {
            device.Key(keyCode, isDown);
            return;
        }

        if (!FallbackKeys.TryGet(keyCode, out var key))
        {
            return;
        }

        fallback ??= EventSimulator.Create("Sidekick Touch");
        if (isDown)
        {
            fallback.SimulateKeyPress(key);
        }
        else
        {
            fallback.SimulateKeyRelease(key);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (sync)
        {
            mouse?.Dispose();
            keyboard?.Dispose();
            fallback?.Dispose();
            catcher?.Dispose();
            mouse = null;
            keyboard = null;
            fallback = null;
            hasFailed = true;
        }
    }

    private sealed class TouchCopy(LinuxTouchPlatform platform) : IDisposable
    {
        private int isDisposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref isDisposed, 1) == 0)
            {
                Interlocked.Decrement(ref platform.touchCopies);
            }
        }
    }
}
