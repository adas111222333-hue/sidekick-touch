using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Threading;
using Sidekick.Avalonia.Controls;
using Sidekick.Common.Cache;
using Sidekick.Common.Extensions;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Common.Ui.Views;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// Price checks with a finger: tap the floating button, then tap an item. Between the two taps a sheet covers the game, so
/// the second tap isn't a click in the game. Sidekick then moves the real mouse pointer to the item and copies it, like a
/// hotkey would.
/// </summary>
public sealed class TouchController : IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// How long the button waits for an item before it gives up.
    /// </summary>
    private static readonly TimeSpan PickTimeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// How long to wait for the game to get the focus back after the prices close.
    /// </summary>
    private static readonly TimeSpan FocusTimeout = TimeSpan.FromMilliseconds(700);

    /// <summary>
    /// How long the desktop needs to take the sheet away, so the pointer enters the game and not the sheet.
    /// </summary>
    private static readonly TimeSpan SheetDelay = TimeSpan.FromMilliseconds(80);

    /// <summary>
    /// How long the game gets to notice the item under the pointer. The second try waits longer, for a busy game.
    /// </summary>
    private static readonly TimeSpan[] HoverDelays = [TimeSpan.FromMilliseconds(180), TimeSpan.FromMilliseconds(450)];

    /// <summary>
    /// A touch next to the prices can close them before the button hears about its tap, which should not start a new
    /// price check then.
    /// </summary>
    private static readonly TimeSpan JustClosedTime = TimeSpan.FromMilliseconds(500);

    private readonly ITouchPlatform? platform;
    private readonly IProcessProvider processProvider;
    private readonly IViewLocator viewLocator;
    private readonly IClipboardProvider clipboardProvider;
    private readonly IScopedCacheProvider scopedCacheProvider;
    private readonly ISettingsService settingsService;
    private readonly IApplicationService applicationService;
    private readonly TouchKeyboard keyboard;
    private readonly ILogger<TouchController> logger;

    private DispatcherTimer? timer;
    private TouchButtonWindow? button;
    private TouchButtonWindow? keyboardButton;
    private TouchSheetWindow? sheet;
    private TouchHintWindow? hint;
    private TouchCurtain? curtain;
    private OverlayWindow? overlay;

    private TouchButtonState state = TouchButtonState.Ready;
    private bool isStarting;
    private bool isPreparing;
    private bool isOverlayFromTouch;
    private bool wasOverlayVisible;
    private bool wasOpenWhenPressed;
    private long overlayClosedAt;
    private long touchCheckAt;
    private long pickingSince;

    private bool isEnabled;
    private bool isKeyboardInGame;
    private double size = 64;
    private double opacity = 0.8;
    private double fractionX = 0.6;
    private double fractionY = 0.03;

    public TouchController(
        IServiceProvider serviceProvider,
        IProcessProvider processProvider,
        IViewLocator viewLocator,
        IClipboardProvider clipboardProvider,
        IScopedCacheProvider scopedCacheProvider,
        ISettingsService settingsService,
        IApplicationService applicationService,
        TouchKeyboard keyboard,
        ILogger<TouchController> logger)
    {
        platform = serviceProvider.GetService<ITouchPlatform>();
        this.processProvider = processProvider;
        this.viewLocator = viewLocator;
        this.clipboardProvider = clipboardProvider;
        this.scopedCacheProvider = scopedCacheProvider;
        this.settingsService = settingsService;
        this.applicationService = applicationService;
        this.keyboard = keyboard;
        this.logger = logger;
    }

    private static IClassicDesktopStyleApplicationLifetime? Desktop => Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;

    private bool IsOverlayVisible => overlay is { IsVisible: true };

    /// <summary>
    /// Starts showing the button whenever the game is there. Must be called on the UI thread. Does nothing on platforms
    /// without touch support.
    /// </summary>
    public void Start()
    {
        if (platform == null || timer != null)
        {
            return;
        }

        settingsService.OnSettingsChanged += OnSettingsChanged;
        timer = new DispatcherTimer(RefreshInterval, DispatcherPriority.Background, (_, _) => Refresh());
        timer.Start();
    }

    /// <summary>
    /// Brings the windows in line with what is going on: which window has the focus, whether prices are shown, and the
    /// settings.
    /// </summary>
    private void Refresh()
    {
        try
        {
            if (!EnsureStarted() || button == null || GetScreen() is not { } screen)
            {
                return;
            }

            FollowOverlay();
            var isPlaying = processProvider.IsPathOfExileInFocus || processProvider.IsSidekickInFocus;
            if (state == TouchButtonState.Picking && !isPreparing && (!processProvider.IsPathOfExileInFocus || Stopwatch.GetElapsedTime(pickingSince) > PickTimeout))
            {
                StopPicking();
            }

            if (!isEnabled || (!isPlaying && state == TouchButtonState.Ready))
            {
                if (button is { IsVisible: true, IsTouched: false })
                {
                    button.Hide();
                }

                curtain?.Hide();
                HideKeyboardButton();
                if (!isPlaying)
                {
                    keyboard.Close();
                }

                return;
            }

            RefreshCurtain(screen, isPlaying);

            button.State = state == TouchButtonState.Ready && IsOverlayVisible ? TouchButtonState.Close : state;
            button.IdleOpacity = opacity;
            if (!button.IsTouched)
            {
                var wasVisible = button.IsVisible;
                button.ShowAt(StepAside(GetArea(screen), GetButtonArea(screen), screen.Scaling));
                if (!wasVisible)
                {
                    button.Raise();
                }
            }

            RefreshKeyboardButton(screen, button);
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not refresh the touch button.");
        }
    }

    /// <summary>
    /// The windows are only created once Sidekick has started, since nothing knows before where the game is.
    /// </summary>
    private bool EnsureStarted()
    {
        if (button != null)
        {
            return true;
        }

        if (isStarting || platform == null || !applicationService.HasInitialized)
        {
            return false;
        }

        isStarting = true;
        _ = StartWindowsAsync(platform);
        return false;
    }

    private async Task StartWindowsAsync(ITouchPlatform touchPlatform)
    {
        try
        {
            await LoadSettingsAsync();
            if (isEnabled)
            {
                touchPlatform.Prepare();
            }

            sheet = new TouchSheetWindow(touchPlatform);
            sheet.Picked += position => _ = CheckAsync(position);
            hint = new TouchHintWindow(touchPlatform);
            curtain = new TouchCurtain(touchPlatform);
            curtain.Tapped += CloseOverlay;

            var window = new TouchButtonWindow(touchPlatform);
            window.Pressed += () => wasOpenWhenPressed = IsOverlayVisible || Stopwatch.GetElapsedTime(overlayClosedAt) < JustClosedTime;
            window.ButtonTapped += () => _ = OnTappedAsync();

            // In the window of the prices, since the game covers the regular one.
            window.Held += () =>
            {
                StopPicking();
                OpenFromTouch("/settings/touch");
            };
            window.Dragging += OnDragging;
            window.Dropped += OnDropped;
            button = window;

            keyboardButton = new TouchButtonWindow(touchPlatform) { State = TouchButtonState.Keyboard };
            keyboardButton.ButtonTapped += () => _ = keyboard.ToggleAsync();

            // It hangs on to the main button, so it can't be dragged away on its own.
            keyboardButton.Dropped += _ => Refresh();
            keyboard.Changed += Refresh;
            logger.LogInformation("[Touch] The touch button is ready. Virtual input: {HasVirtualInput}.", touchPlatform.HasVirtualInput);
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not start the touch button.");
        }
    }

    #region Picking an item

    private async Task OnTappedAsync()
    {
        try
        {
            switch (state)
            {
                case TouchButtonState.Picking:
                    StopPicking();
                    return;
                case TouchButtonState.Checking:
                    return;
            }

            if (wasOpenWhenPressed)
            {
                CloseOverlay();
                return;
            }

            await StartPickingAsync();
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not start picking an item.");
            StopPicking();
        }
        finally
        {
            Refresh();
        }
    }

    private async Task StartPickingAsync()
    {
        if (platform == null || sheet == null || button == null || GetScreen() is not { } screen)
        {
            return;
        }

        if (!await WaitForGameAsync())
        {
            ShowHint("Tap into Path of Exile first, then try again.");
            return;
        }

        keyboard.Close();
        state = TouchButtonState.Picking;
        pickingSince = Stopwatch.GetTimestamp();
        isPreparing = true;
        try
        {
            button.State = state;
            hint?.Dismiss();

            // With a controller, the game only copies items after it switched to the mouse, and that rearranges its windows.
            // Moving the mouse now lets the player pick the item where it really is.
            var area = GetArea(screen);
            await platform.MovePointerAsync(area.X + area.Width / 2, area.Y + area.Height / 2, GetDesktopArea());
            await Task.Delay(platform.HasVirtualInput ? 150 : 500);
            if (state != TouchButtonState.Picking)
            {
                return;
            }

            if (!processProvider.IsPathOfExileInFocus)
            {
                state = TouchButtonState.Ready;
                if (!platform.HasVirtualInput)
                {
                    ShowHint("KDE asks for a permission. Allow it, then tap the button again.");
                }

                return;
            }

            sheet.ShowPicking(area, "Tap the item to price check", IsHintAtBottom);
            sheet.Raise();
            RaiseControls();
            pickingSince = Stopwatch.GetTimestamp();
        }
        finally
        {
            isPreparing = false;
        }
    }

    private void StopPicking()
    {
        if (state == TouchButtonState.Picking)
        {
            state = TouchButtonState.Ready;
        }

        if (sheet is { IsVisible: true })
        {
            sheet.Hide();
        }
    }

    private async Task CheckAsync(PixelPoint position)
    {
        if (state != TouchButtonState.Picking || platform == null)
        {
            return;
        }

        if (button?.Area.Contains(position.X, position.Y) == true)
        {
            StopPicking();
            Refresh();
            return;
        }

        StopPicking();
        state = TouchButtonState.Checking;
        Refresh();
        try
        {
            await Task.Delay(SheetDelay);
            var text = await CopyItemAsync(platform, position);
            if (text != null)
            {
                logger.LogInformation("[Touch] Copied an item.");
                scopedCacheProvider.Clear();
                OpenFromTouch($"/item/{text.EncodeBase64Url()}");
            }
            else if (platform.HasVirtualInput)
            {
                ShowHint("No item there. Tap right on an item.");
            }
            else
            {
                OpenFromTouch("/item/copy-failed");
            }
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] The price check failed.");
            ShowHint("The price check failed. The logs have the details.");
        }
        finally
        {
            state = TouchButtonState.Ready;
            Refresh();
        }
    }

    private async Task<string?> CopyItemAsync(ITouchPlatform touchPlatform, PixelPoint position)
    {
        foreach (var hoverDelay in HoverDelays)
        {
            await touchPlatform.MovePointerAsync(position.X, position.Y, GetDesktopArea());
            await Task.Delay(hoverDelay);
            if (!await WaitForGameAsync())
            {
                return null;
            }

            using (touchPlatform.BeginTouchCopy())
            {
                if (await clipboardProvider.Copy() is { } text)
                {
                    return text;
                }
            }
        }

        return null;
    }

    private async Task<bool> WaitForGameAsync()
    {
        var start = Stopwatch.GetTimestamp();
        while (!processProvider.IsPathOfExileInFocus)
        {
            if (Stopwatch.GetElapsedTime(start) > FocusTimeout)
            {
                return false;
            }

            await Task.Delay(20);
        }

        return true;
    }

    private bool IsHintAtBottom => fractionY < 0.5;

    private void ShowHint(string text)
    {
        if (GetScreen() is { } screen)
        {
            hint?.Show(GetArea(screen), screen.Scaling, text, IsHintAtBottom);
        }
    }

    #endregion

    #region Prices

    private void OpenFromTouch(string url)
    {
        isOverlayFromTouch = true;
        touchCheckAt = Stopwatch.GetTimestamp();
        viewLocator.Open(SidekickViewType.Overlay, url);
    }

    private void CloseOverlay()
    {
        keyboard.Close();
        curtain?.Hide();
        viewLocator.Close(SidekickViewType.Overlay);
        Refresh();
    }

    /// <summary>
    /// Finds the window with the prices, which Sidekick creates and releases as needed, and follows its place.
    /// </summary>
    private void FollowOverlay()
    {
        var current = Desktop?.Windows.OfType<OverlayWindow>().LastOrDefault();
        if (!ReferenceEquals(current, overlay))
        {
            overlay = current;
            if (current != null)
            {
                current.PropertyChanged += (_, e) =>
                {
                    if (e.Property == Visual.IsVisibleProperty || e.Property == TopLevel.FrameSizeProperty || e.Property == TopLevel.ClientSizeProperty)
                    {
                        Dispatcher.UIThread.Post(Refresh);
                    }
                };
                current.PositionChanged += (_, _) => Dispatcher.UIThread.Post(Refresh);
            }
        }

        if (wasOverlayVisible && !IsOverlayVisible)
        {
            overlayClosedAt = Stopwatch.GetTimestamp();
            isOverlayFromTouch = false;
            keyboard.Close();
        }
        else if (isOverlayFromTouch && !wasOverlayVisible && overlay is { IsVisible: true } opened)
        {
            _ = FocusOverlayAsync(opened);
        }
        else if (isOverlayFromTouch && !IsOverlayVisible && Stopwatch.GetElapsedTime(touchCheckAt) > TimeSpan.FromSeconds(5))
        {
            isOverlayFromTouch = false;
        }

        wasOverlayVisible = IsOverlayVisible;
    }

    /// <summary>
    /// Sidekick leaves the focus to the game while it shows prices. A game that locks the mouse then also gets the first tap
    /// on them, so after a price check with a finger, the prices take the focus right away.
    /// </summary>
    private async Task FocusOverlayAsync(OverlayWindow window)
    {
        try
        {
            // The window manager ignores the request until it knows the new window.
            var start = Stopwatch.GetTimestamp();
            while (window.IsVisible && !processProvider.IsSidekickInFocus && Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(2))
            {
                if (window.TryGetPlatformHandle() is { } handle)
                {
                    platform?.Activate(handle.Handle, handle.HandleDescriptor);
                }

                await Task.Delay(40);
            }
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not give the prices the focus.");
        }
    }

    private void RefreshCurtain(Screen screen, bool isPlaying)
    {
        if (curtain == null)
        {
            return;
        }

        if (!isPlaying || !isOverlayFromTouch || overlay is not { IsVisible: true } window)
        {
            curtain.Hide();
            return;
        }

        if (curtain.Show(GetArea(screen), GetWindowArea(window)))
        {
            RaiseControls();
        }
    }

    /// <summary>
    /// The place of a window, with a few pixels more, so its edges stay reachable to resize it.
    /// </summary>
    private static TouchArea GetWindowArea(BaseWindow window)
    {
        var margin = (int)(10 * window.DesktopScaling);
        var frame = window.FrameSize ?? window.ClientSize;
        return new TouchArea(
            window.Position.X - margin,
            window.Position.Y - margin,
            (int)(frame.Width * window.DesktopScaling) + margin * 2,
            (int)(frame.Height * window.DesktopScaling) + margin * 2);
    }

    /// <summary>
    /// Moves the button next to the window of Sidekick while it would cover it. When there is no space on either side, it goes to the
    /// corner of the screen that covers the least.
    /// </summary>
    private TouchArea StepAside(TouchArea screen, TouchArea place, double scaling)
    {
        BaseWindow? window = IsOverlayVisible ? overlay : Desktop?.Windows.OfType<StandardWindow>().LastOrDefault(candidate => candidate is { IsVisible: true, IsActive: true });
        if (window == null)
        {
            return place;
        }

        // Together with the keyboard button below it.
        var prices = GetWindowArea(window);
        var height = place.Height * 2;
        if (place.X >= prices.Right || place.Right <= prices.X || place.Y >= prices.Bottom || place.Y + height <= prices.Y)
        {
            return place;
        }

        var gap = (int)(8 * scaling);
        var left = prices.X - gap - place.Width;
        var right = prices.Right + gap;
        var hasLeft = left >= screen.X;
        var hasRight = right + place.Width <= screen.Right;
        if (!hasLeft && !hasRight)
        {
            return place with { X = screen.Right - place.Width, Y = screen.Bottom - place.Height };
        }

        var isCloserToLeft = place.X - left <= right - place.X;
        return place with { X = hasLeft && (isCloserToLeft || !hasRight) ? left : right };
    }

    private void RaiseControls()
    {
        button?.Raise();
        keyboardButton?.Raise();
        keyboard.Raise();
    }

    #endregion

    #region Keyboard button

    /// <summary>
    /// Shows the keyboard button below the main one, or above it at the bottom of the screen. Not while an item is picked,
    /// since that is one thing less to hit by accident.
    /// </summary>
    private void RefreshKeyboardButton(Screen screen, TouchButtonWindow main)
    {
        if (keyboardButton == null)
        {
            return;
        }

        var isInSidekick = IsOverlayVisible || processProvider.IsSidekickInFocus;
        if (state != TouchButtonState.Ready || main.IsTouched || (!isKeyboardInGame && !isInSidekick && !keyboard.IsOpen))
        {
            HideKeyboardButton();
            return;
        }

        keyboardButton.State = keyboard.IsOpen ? TouchButtonState.KeyboardOpen : TouchButtonState.Keyboard;
        keyboardButton.IdleOpacity = opacity;
        if (keyboardButton.IsTouched)
        {
            return;
        }

        var area = GetArea(screen);
        var pixels = main.Area.Width * 4 / 5;
        var gap = (int)(10 * screen.Scaling);
        var below = main.Area.Bottom + gap;
        var wasVisible = keyboardButton.IsVisible;
        keyboardButton.ShowAt(new TouchArea(
            main.Area.X + (main.Area.Width - pixels) / 2,
            below + pixels <= area.Bottom ? below : main.Area.Y - gap - pixels,
            pixels,
            pixels));
        if (!wasVisible)
        {
            keyboardButton.Raise();
        }
    }

    private void HideKeyboardButton()
    {
        if (keyboardButton is { IsVisible: true, IsTouched: false })
        {
            keyboardButton.Hide();
        }
    }

    #endregion

    #region Moving the button

    private void OnDragging(PixelPoint moved)
    {
        if (button == null || sheet == null || GetScreen() is not { } screen)
        {
            return;
        }

        StopPickingForDrag();
        sheet.ShowDropTarget(GetArea(screen), Clamp(GetArea(screen), button.Area, moved));
    }

    private void OnDropped(PixelPoint? moved)
    {
        if (sheet is { IsVisible: true })
        {
            sheet.Hide();
        }

        if (moved is not { } distance || button == null || GetScreen() is not { } screen)
        {
            return;
        }

        var area = GetArea(screen);
        var target = Clamp(area, button.Area, distance);
        fractionX = ToFraction(target.X - area.X, area.Width - target.Width);
        fractionY = ToFraction(target.Y - area.Y, area.Height - target.Height);
        Refresh();
        _ = SavePlaceAsync(fractionX, fractionY);
    }

    private void StopPickingForDrag()
    {
        if (state == TouchButtonState.Picking)
        {
            state = TouchButtonState.Ready;
        }
    }

    private async Task SavePlaceAsync(double x, double y)
    {
        try
        {
            await settingsService.SetAsync(TouchSettingKeys.ButtonX, x.ToString("0.####", CultureInfo.InvariantCulture));
            await settingsService.SetAsync(TouchSettingKeys.ButtonY, y.ToString("0.####", CultureInfo.InvariantCulture));
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not save the place of the button.");
        }
    }

    private static TouchArea Clamp(TouchArea screen, TouchArea area, PixelPoint moved) => area with
    {
        X = Math.Clamp(area.X + moved.X, screen.X, Math.Max(screen.X, screen.Right - area.Width)),
        Y = Math.Clamp(area.Y + moved.Y, screen.Y, Math.Max(screen.Y, screen.Bottom - area.Height)),
    };

    private static double ToFraction(int offset, int space) => space <= 0 ? 0 : Math.Clamp((double)offset / space, 0, 1);

    #endregion

    #region Screens and settings

    private Screen? GetScreen() => button?.Screens.Primary ?? button?.Screens.All.FirstOrDefault();

    private static TouchArea GetArea(Screen screen) => new(screen.Bounds.X, screen.Bounds.Y, screen.Bounds.Width, screen.Bounds.Height);

    private TouchArea GetDesktopArea()
    {
        var screens = button?.Screens.All ?? [];
        if (screens.Count == 0)
        {
            return default;
        }

        var left = screens.Min(screen => screen.Bounds.X);
        var top = screens.Min(screen => screen.Bounds.Y);
        return new TouchArea(left, top, screens.Max(screen => screen.Bounds.Right) - left, screens.Max(screen => screen.Bounds.Bottom) - top);
    }

    private TouchArea GetButtonArea(Screen screen)
    {
        var area = GetArea(screen);
        var pixels = Math.Min((int)Math.Round(size * screen.Scaling), Math.Min(area.Width, area.Height));
        return new TouchArea(
            area.X + (int)Math.Round(fractionX * (area.Width - pixels)),
            area.Y + (int)Math.Round(fractionY * (area.Height - pixels)),
            pixels,
            pixels);
    }

    private void OnSettingsChanged(string[] keys)
    {
        if (!keys.Any(TouchSettingKeys.Defaults.ContainsKey))
        {
            return;
        }

        Dispatcher.UIThread.Post(async void () =>
        {
            try
            {
                await LoadSettingsAsync();
                if (keys.Contains(TouchSettingKeys.KeyboardX))
                {
                    keyboard.ReloadPlace();
                }

                if (isEnabled)
                {
                    platform?.Prepare();
                }

                Refresh();
            }
            catch (Exception e)
            {
                logger.LogError(e, "[Touch] Could not read the settings.");
            }
        });
    }

    private async Task LoadSettingsAsync()
    {
        isEnabled = await settingsService.GetBoolAsync(TouchSettingKeys.ButtonEnabled);
        isKeyboardInGame = await settingsService.GetBoolAsync(TouchSettingKeys.KeyboardInGame);
        size = Math.Clamp(await GetNumberAsync(TouchSettingKeys.ButtonSize, 64), 32, 160);
        opacity = Math.Clamp(await GetNumberAsync(TouchSettingKeys.ButtonOpacity, 0.8), 0.15, 1);
        fractionX = Math.Clamp(await GetNumberAsync(TouchSettingKeys.ButtonX, 0.6), 0, 1);
        fractionY = Math.Clamp(await GetNumberAsync(TouchSettingKeys.ButtonY, 0.03), 0, 1);
    }

    private async Task<double> GetNumberAsync(string key, double fallback)
    {
        var text = await settingsService.GetStringAsync(key);
        return double.TryParse(text, CultureInfo.InvariantCulture, out var number) ? number : fallback;
    }

    #endregion

    /// <inheritdoc/>
    public void Dispose()
    {
        settingsService.OnSettingsChanged -= OnSettingsChanged;
        timer?.Stop();
    }
}
