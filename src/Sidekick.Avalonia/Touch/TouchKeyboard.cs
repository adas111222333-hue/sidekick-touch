using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Threading;
using Sidekick.Avalonia.Builds;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Common.Ui.Touch;
using Sidekick.Common.Ui.Views;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// Opens, places and closes the on-screen keyboard: a small number pad next to number fields, a full keyboard for
/// everything else, including the game.
/// </summary>
public sealed class TouchKeyboard(
    IServiceProvider serviceProvider,
    ISettingsService settingsService,
    IProcessProvider processProvider,
    TouchMode touchMode,
    ILogger<TouchKeyboard> logger) : ITouchKeyboard, IDisposable
{
    /// <summary>
    /// How long to wait before closing after a field was left, since the next field may only get the focus a moment later.
    /// </summary>
    private static readonly TimeSpan LeaveDelay = TimeSpan.FromMilliseconds(250);

    private static readonly TimeSpan TouchTime = TimeSpan.FromMilliseconds(600);

    private readonly ITouchPlatform? platform = serviceProvider.GetService<ITouchPlatform>();

    private TouchKeyboardWindow? window;

    private TouchSheetWindow? sheet;

    private bool isAutomatic;

    /// <summary>
    /// The page with the text field the user is in, if any.
    /// </summary>
    private ITouchPage? typingPage;

    private TouchArea? lastField;

    private long openedAt;

    private double? fractionX;

    private double? fractionY;

    private bool isPlaceLoaded;

    /// <summary>
    /// Raised on the UI thread after the keyboard opened or closed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Gets a value indicating whether the keyboard is shown.
    /// </summary>
    public bool IsOpen => window is { IsVisible: true };

    /// <inheritdoc/>
    public bool WasJustTouched => window is { TouchedAt: > 0 } keyboard && Stopwatch.GetElapsedTime(keyboard.TouchedAt) < TouchTime;

    /// <inheritdoc/>
    public void OnFieldTapped(ITouchPage page, TouchField field) => Dispatcher.UIThread.Post(async void () =>
    {
        try
        {
            typingPage = page;
            if (platform == null || !await touchMode.IsOnAsync() || !await settingsService.GetBoolAsync(TouchSettingKeys.KeyboardAutomatic))
            {
                return;
            }

            // A keyboard the player opened stays the way it is.
            if (IsOpen && !isAutomatic)
            {
                return;
            }

            await OpenAsync(field.IsNumeric, GetFieldArea(field, page.View), isOpenedByField: true);
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not open the keyboard.");
        }
    });

    /// <inheritdoc/>
    public void OnFieldEntered(ITouchPage page) => Dispatcher.UIThread.Post(() => typingPage = page);

    /// <inheritdoc/>
    public void OnFieldLeft(ITouchPage page) => Dispatcher.UIThread.Post(() =>
    {
        if (typingPage != page)
        {
            return;
        }

        typingPage = null;
        var leftAt = Stopwatch.GetTimestamp();
        DispatcherTimer.RunOnce(() =>
        {
            if (IsOpen && isAutomatic && openedAt < leftAt)
            {
                Close();
            }
        }, LeaveDelay);
    });

    /// <summary>
    /// Opens the full keyboard, or closes the keyboard when it is open.
    /// </summary>
    public async Task ToggleAsync()
    {
        if (IsOpen)
        {
            Close();
            return;
        }

        await OpenAsync(isNumberPad: false, field: null, isOpenedByField: false);
    }

    /// <summary>
    /// Closes the keyboard.
    /// </summary>
    public void Close()
    {
        if (window is not { IsVisible: true } keyboard)
        {
            return;
        }

        keyboard.ReleaseAll();
        keyboard.Hide();
        Changed?.Invoke();
    }

    /// <summary>
    /// Puts the keyboard above windows that were shown after it.
    /// </summary>
    public void Raise() => window?.Raise();

    private async Task OpenAsync(bool isNumberPad, TouchArea? field, bool isOpenedByField)
    {
        if (platform == null)
        {
            return;
        }

        await LoadPlaceAsync();
        var keyboard = window ??= Create(platform);
        if (GetScreen(keyboard) is not { } screen)
        {
            return;
        }

        lastField = field;
        isAutomatic = isOpenedByField;
        openedAt = Stopwatch.GetTimestamp();
        platform.Prepare();
        keyboard.IsNumberPad = isNumberPad;
        keyboard.ShowAt(GetPlace(screen, isNumberPad, field));
        keyboard.Raise();
        Changed?.Invoke();
    }

    private TouchKeyboardWindow Create(ITouchPlatform touchPlatform)
    {
        var keyboard = new TouchKeyboardWindow(touchPlatform, TypeOnPage);
        sheet = new TouchSheetWindow(touchPlatform);
        keyboard.CloseRequested += () =>
        {
            // Leaving the field is what tells the page that the text or number is complete. A button that waits for it, like to search, works right
            // away then.
            if (typingPage is { } page && IsInFront(page.View))
            {
                page.Type(new TouchInput("Done"));
            }

            Close();
        };
        keyboard.SwitchRequested += () => _ = OpenAsync(!keyboard.IsNumberPad, lastField, isAutomatic);
        keyboard.Dragging += moved =>
        {
            if (GetScreen(keyboard) is { } screen)
            {
                sheet.ShowDropTarget(GetArea(screen), Clamp(GetArea(screen), keyboard.Area, moved), isRound: false);
            }
        };
        keyboard.Dropped += OnDropped;
        return keyboard;
    }

    /// <summary>
    /// Types directly in a page of Sidekick, without the detour through the desktop.
    /// </summary>
    /// <param name="input">What to type, or null for keys that only the desktop can press.</param>
    /// <returns>False when the key has to be pressed the regular way, like for the game.</returns>
    private bool TypeOnPage(TouchInput? input)
    {
        if (typingPage is not { } page || !IsInFront(page.View))
        {
            // Pages of others, like in the browser for build guides, get regular keys.
            if (processProvider.IsSidekickInFocus)
            {
                FocusPage();
            }

            return false;
        }

        if (input is { Action: "Paste" })
        {
            _ = PasteAsync(page);
            return true;
        }

        if (input != null)
        {
            page.Type(input);
            return true;
        }

        FocusPage();
        return false;
    }

    private async Task PasteAsync(ITouchPage page)
    {
        try
        {
            if (await serviceProvider.GetRequiredService<IClipboardProvider>().GetText() is { Length: > 0 } text)
            {
                page.Type(new TouchInput("text", text.Trim()));
            }
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not paste.");
        }
    }

    /// <summary>
    /// The prices are always in front of the game. The other window is only while it is the active one.
    /// </summary>
    private bool IsInFront(SidekickViewType view) => GetBrowser() == null && (view == SidekickViewType.Overlay
        ? GetWindows().Any(window => window is OverlayWindow { IsVisible: true })
        : processProvider.IsSidekickInFocus);

    /// <summary>
    /// Gets the window with a page of another site, like to sign in. It is in front of everything else while it is there.
    /// </summary>
    private static Window? GetBrowser() => GetWindows().LastOrDefault(window => window is GuideBrowserWindow { IsVisible: true } or BrowserWindow { IsVisible: true });

    /// <summary>
    /// Makes sure that keys pressed through the desktop reach the page.
    /// </summary>
    private void FocusPage()
    {
        IEnumerable<Window> owners = GetBrowser() is { } browser ? [browser] : GetWindows().Where(owner => owner is OverlayWindow or StandardWindow && owner.IsVisible);
        foreach (var owner in owners)
        {
            if (owner.TryGetPlatformHandle() is { } handle)
            {
                platform?.FocusContent(handle.Handle, handle.HandleDescriptor);
            }
        }
    }

    private static IReadOnlyList<Window> GetWindows() => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Windows ?? [];

    #region Place

    private TouchArea GetPlace(Screen screen, bool isNumberPad, TouchArea? field)
    {
        var area = GetArea(screen);
        var margin = (int)(12 * screen.Scaling);
        var width = Math.Min(area.Width, (int)((isNumberPad ? 340 : 1010) * screen.Scaling));
        var height = Math.Min(area.Height, (int)((isNumberPad ? 320 : 366) * screen.Scaling));
        var place = new TouchArea(area.X + (area.Width - width) / 2, area.Bottom - height - margin, width, height);

        if (isNumberPad)
        {
            if (field is not { } target)
            {
                return place;
            }

            // Next to the line of the field, and above or below it, so the shortcuts that show up beside it stay visible.
            var gap = (int)(44 * screen.Scaling);
            var isBelow = target.Bottom + gap + height <= area.Bottom - margin;
            var y = isBelow ? target.Bottom + gap : target.Y - gap - height;
            return Clamp(area, place with { X = target.Right + margin, Y = y }, default);
        }

        if (fractionX is { } x && fractionY is { } fraction)
        {
            return place with
            {
                X = area.X + (int)Math.Round(x * (area.Width - width)),
                Y = area.Y + (int)Math.Round(fraction * (area.Height - height)),
            };
        }

        // At the top when the bottom would cover the field, or wherever it covers less of it on a small screen.
        var top = place with { Y = area.Y + margin };
        return field is { } covered && covered.Bottom - place.Y > Math.Max(0, top.Bottom - covered.Y) ? top : place;
    }

    /// <summary>
    /// Converts the place of a field in its page to screen pixels.
    /// </summary>
    private static TouchArea? GetFieldArea(TouchField field, SidekickViewType view)
    {
        var windows = GetWindows();
        Window? owner = view == SidekickViewType.Overlay
            ? windows.OfType<OverlayWindow>().LastOrDefault(candidate => candidate.IsVisible)
            : windows.OfType<StandardWindow>().LastOrDefault(candidate => candidate.IsVisible);
        if (owner == null)
        {
            return null;
        }

        var size = owner.ClientSize;
        var topLeft = owner.PointToScreen(new Point(field.Left * size.Width, field.Top * size.Height));
        var bottomRight = owner.PointToScreen(new Point(field.Right * size.Width, field.Bottom * size.Height));
        return new TouchArea(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
    }

    private void OnDropped(PixelPoint? moved)
    {
        if (sheet is { IsVisible: true })
        {
            sheet.Hide();
        }

        if (moved is not { } distance || window is not { } keyboard || GetScreen(keyboard) is not { } screen)
        {
            return;
        }

        var area = GetArea(screen);
        var place = Clamp(area, keyboard.Area, distance);
        keyboard.ShowAt(place);
        if (keyboard.IsNumberPad)
        {
            // The pad goes next to the next field again.
            return;
        }

        fractionX = area.Width > place.Width ? (double)(place.X - area.X) / (area.Width - place.Width) : 0;
        fractionY = area.Height > place.Height ? (double)(place.Y - area.Y) / (area.Height - place.Height) : 0;
        _ = SavePlaceAsync(fractionX.Value, fractionY.Value);
    }

    private async Task LoadPlaceAsync()
    {
        if (isPlaceLoaded)
        {
            return;
        }

        isPlaceLoaded = true;
        fractionX = Parse(await settingsService.GetStringAsync(TouchSettingKeys.KeyboardX));
        fractionY = Parse(await settingsService.GetStringAsync(TouchSettingKeys.KeyboardY));

        static double? Parse(string? text) => double.TryParse(text, CultureInfo.InvariantCulture, out var number) ? Math.Clamp(number, 0, 1) : null;
    }

    private async Task SavePlaceAsync(double x, double y)
    {
        try
        {
            await settingsService.SetAsync(TouchSettingKeys.KeyboardX, x.ToString("0.####", CultureInfo.InvariantCulture));
            await settingsService.SetAsync(TouchSettingKeys.KeyboardY, y.ToString("0.####", CultureInfo.InvariantCulture));
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not save the place of the keyboard.");
        }
    }

    /// <summary>
    /// Forgets where the keyboard was dragged to, after the settings were restored.
    /// </summary>
    public void ReloadPlace() => isPlaceLoaded = false;

    private static Screen? GetScreen(Window window) => window.Screens.Primary ?? window.Screens.All.FirstOrDefault();

    private static TouchArea GetArea(Screen screen) => new(screen.Bounds.X, screen.Bounds.Y, screen.Bounds.Width, screen.Bounds.Height);

    private static TouchArea Clamp(TouchArea screen, TouchArea area, PixelPoint moved) => area with
    {
        X = Math.Clamp(area.X + moved.X, screen.X, Math.Max(screen.X, screen.Right - area.Width)),
        Y = Math.Clamp(area.Y + moved.Y, screen.Y, Math.Max(screen.Y, screen.Bottom - area.Height)),
    };

    #endregion

    /// <inheritdoc/>
    public void Dispose()
    {
        // The services are closed from the background when the system asks Sidekick to quit. The window belongs to the thread of the UI.
        if (window is not { } keyboard) return;

        if (Dispatcher.UIThread.CheckAccess()) keyboard.ReleaseAll();
        else Dispatcher.UIThread.Post(keyboard.ReleaseAll);
    }
}
