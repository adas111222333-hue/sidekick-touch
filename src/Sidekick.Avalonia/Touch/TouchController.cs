using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Threading;
using Sidekick.Avalonia.Builds;
using Sidekick.Avalonia.Controls;
using Sidekick.Avalonia.Notices;
using Sidekick.Avalonia.Services;
using Sidekick.Builds;
using Sidekick.Builds.Models;
using Sidekick.Common.Cache;
using Sidekick.Common.Extensions;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Common.Ui.Touch;
using Sidekick.Common.Ui.Views;
using Sidekick.Modules.Builds;
using Sidekick.Modules.Builds.Characters;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// Price checks with a finger: tap the floating button, then tap an item. Between the two taps a sheet covers the game, so
/// the second tap isn't a click in the game. Sidekick then moves the real mouse pointer to the item and copies it, like a
/// hotkey would.
/// </summary>
public sealed class TouchController : IItemPicker, IPlayerScreen, IGameTyper, IDisposable
{
    private const string ClipboardPlaceholder = "Sidekick Touch is waiting for an item.";

    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// How long the button waits for an item before it gives up.
    /// </summary>
    private static readonly TimeSpan PickTimeout = TimeSpan.FromSeconds(30);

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

    /// <summary>
    /// How long the game may be without the focus while an item is picked.
    /// </summary>
    private static readonly TimeSpan FocusPatience = TimeSpan.FromMilliseconds(700);

    /// <summary>
    /// How long an open window may stay when collecting starts, and how long to wait for the next item.
    /// </summary>
    private static readonly TimeSpan CollectorStart = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan CollectorPatience = TimeSpan.FromMinutes(2);

    private readonly ITouchPlatform? platform;
    private readonly IProcessProvider processProvider;
    private readonly IViewLocator viewLocator;
    private readonly IClipboardProvider clipboardProvider;
    private readonly IInputProvider inputProvider;
    private readonly IScopedCacheProvider scopedCacheProvider;
    private readonly ISettingsService settingsService;
    private readonly IApplicationService applicationService;
    private readonly TouchKeyboard keyboard;
    private readonly BuildHud buildHud;
    private readonly TouchMode touchMode;
    private readonly NoticeOverlay notices;
    private readonly WindowFocus windowFocus;
    private readonly LastPage lastPage;
    private readonly ILogger<TouchController> logger;

    private DispatcherTimer? timer;
    private TouchButtonWindow? button;
    private TouchButtonWindow? keyboardButton;
    private TouchSheetWindow? sheet;
    private TouchHintWindow? hint;
    private TouchCurtain? curtain;
    private PageShield? shield;
    private TouchAim? aim;
    private TouchButtonWindow? nextButton;
    private TouchButtonWindow? buildButton;
    private TouchButtonWindow? minimizeButton;
    private TouchButtonWindow? toolsButton;
    private GameSwitcher? gameSwitcher;

    /// <summary>
    /// Who takes the picked items instead of a price check, or null.
    /// </summary>
    private IItemCollector? collector;

    /// <summary>
    /// When the last item was collected, and whether there was any.
    /// </summary>
    private long collectedAt;
    private bool hasCollected;
    private OverlayWindow? overlay;

    private TouchButtonState state = TouchButtonState.Ready;
    private bool isStarting;
    private bool isPreparing;
    private bool isOverlayFromTouch;
    private bool wasOverlayVisible;
    private bool wasOpenWhenPressed;
    private long overlayClosedAt;
    private long touchCheckAt;

    /// <summary>
    /// Whether the page above the game was closed for another program, so it comes back later.
    /// </summary>
    private bool hasMadeRoom;
    private long pickingSince;

    /// <summary>
    /// What the player aims at, what the mouse points at, and since when.
    /// </summary>
    private PixelPoint? aimTarget;
    private PixelPoint? aimedAt;
    private long aimedSince;
    private bool isFollowingAim;
    private Task? slidingStart;
    private PixelPoint slidingTarget;

    /// <summary>
    /// Since when the sheet stays until the prices are there, or 0. Without it, the next tap would be a click in the game.
    /// </summary>
    private long coveringSince;

    /// <summary>
    /// Since when the prices are there while the sheet still covers them, or 0.
    /// </summary>
    private long pricesSince;

    /// <summary>
    /// When the game was in front the last time.
    /// </summary>
    private long gameSeenAt;

    /// <summary>
    /// Whether the sheet is there because a finger is on the button.
    /// </summary>
    private bool isGuarding;

    /// <summary>
    /// Whether the game was seen copying an item while the mouse couldn't reach it.
    /// </summary>
    private bool copiesFromAfar;

    /// <summary>
    /// Whether something is being typed in the game.
    /// </summary>
    private bool isTyping;

    private Task clipboardReady = Task.CompletedTask;
    private string? clipboardBefore;

    /// <summary>
    /// Whether the player uses fingers. Without, the windows work the same, only the buttons for fingers stay away.
    /// </summary>
    private bool hasButtons;
    private bool isKeyboardInGame;
    private bool canMinimize;
    private bool hasToolsButton;
    private double size = 64;
    private double opacity = 0.8;
    private double fractionX = 0.6;
    private double fractionY = 0.03;

    public TouchController(
        IServiceProvider serviceProvider,
        IProcessProvider processProvider,
        IViewLocator viewLocator,
        IClipboardProvider clipboardProvider,
        IInputProvider inputProvider,
        IScopedCacheProvider scopedCacheProvider,
        ISettingsService settingsService,
        IApplicationService applicationService,
        TouchKeyboard keyboard,
        BuildHud buildHud,
        TouchMode touchMode,
        NoticeOverlay notices,
        WindowFocus windowFocus,
        LastPage lastPage,
        ILogger<TouchController> logger)
    {
        platform = serviceProvider.GetService<ITouchPlatform>();
        this.processProvider = processProvider;
        this.viewLocator = viewLocator;
        this.clipboardProvider = clipboardProvider;
        this.inputProvider = inputProvider;
        this.scopedCacheProvider = scopedCacheProvider;
        this.settingsService = settingsService;
        this.applicationService = applicationService;
        this.keyboard = keyboard;
        this.buildHud = buildHud;
        this.touchMode = touchMode;
        this.notices = notices;
        this.windowFocus = windowFocus;
        this.lastPage = lastPage;
        this.logger = logger;
    }

    private static IClassicDesktopStyleApplicationLifetime? Desktop => Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;

    private bool IsOverlayVisible => overlay is { IsVisible: true };

    private bool IsGameAway => gameSwitcher is { IsAway: true };

    /// <summary>
    /// Starts showing the button whenever the game is there. Must be called on the UI thread. Does nothing on platforms
    /// without touch support.
    /// </summary>
    public void Start()
    {
        notices.StartSounds();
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
            RefreshShield();
            gameSwitcher?.Refresh();
            RefreshCover();
            if (state == TouchButtonState.Ready && !button.IsTouched && !keyboard.IsOpen && !isTyping)
            {
                platform?.Rest();
            }

            var isPlaying = processProvider.IsPathOfExileInFocus || processProvider.IsSidekickInFocus;
            if (processProvider.IsPathOfExileInFocus || state != TouchButtonState.Picking || isPreparing) gameSeenAt = Stopwatch.GetTimestamp();

            // The game can lose the focus for a blink when a window opens or closes. That is no reason to stop, or the next tap is a click in the game.
            if (state == TouchButtonState.Picking && !isPreparing && (Stopwatch.GetElapsedTime(gameSeenAt) > FocusPatience || Stopwatch.GetElapsedTime(pickingSince) > PickTimeout))
            {
                StopPicking();
            }

            if (!isPlaying && !IsGameAway && state == TouchButtonState.Ready)
            {
                if (button is { IsVisible: true, IsTouched: false })
                {
                    button.Hide();
                }

                curtain?.Hide();
                HideSmallButtons();
                buildHud.Refresh(screen, isPlaying: false);
                notices.Refresh(screen, canShow: false, buttons: null);
                keyboard.Close();

                return;
            }

            if (!isPlaying)
            {
                keyboard.Close();
            }

            RefreshCurtain(screen, isPlaying);

            if (!hasButtons)
            {
                // Without buttons nothing on the screen says that items are still collected, so it ends when the player does something else.
                if (collector != null && (IsOverlayVisible && Stopwatch.GetElapsedTime(collectedAt) > CollectorStart || Stopwatch.GetElapsedTime(collectedAt) > CollectorPatience))
                {
                    collector = null;
                }

                button.Hide();
                HideSmallButtons();
                buildHud.Refresh(screen, processProvider.IsPathOfExileInFocus && !IsOverlayVisible);
                notices.Refresh(screen, processProvider.IsPathOfExileInFocus && !IsOverlayVisible && !isTyping, buttons: null);
                return;
            }

            button.State = state switch
            {
                TouchButtonState.Ready when IsOverlayVisible => TouchButtonState.Close,
                TouchButtonState.Ready when IsGameAway => TouchButtonState.Return,
                _ => state,
            };
            button.CanAim = button.State is TouchButtonState.Ready or TouchButtonState.Picking;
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

            RefreshSmallButtons(screen, button);
            var isOnlyGame = processProvider.IsPathOfExileInFocus && state == TouchButtonState.Ready && !IsOverlayVisible && !button.IsTouched && !keyboard.IsOpen;
            buildHud.Refresh(screen, isOnlyGame);

            // Not while an item is looked up either: the sheet over the game would take the tap.
            notices.Refresh(screen, isOnlyGame && !isTyping && coveringSince == 0 && !isGuarding, GetAllButtons(screen));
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
            sheet = new TouchSheetWindow(touchPlatform);
            sheet.Aimed += OnAimed;
            sheet.Picked += position => _ = CheckAsync(position);
            aim = new TouchAim(touchPlatform, sheet);
            hint = new TouchHintWindow(touchPlatform);
            curtain = new TouchCurtain(touchPlatform);
            curtain.Tapped += CloseOverlay;
            if (OperatingSystem.IsLinux())
            {
                shield = new PageShield(touchPlatform);
                shield.Pressed += FocusPage;
            }

            var window = new TouchButtonWindow(touchPlatform) { CanHold = true };
            window.Pressed += () =>
            {
                wasOpenWhenPressed = IsOverlayVisible || Stopwatch.GetElapsedTime(overlayClosedAt) < JustClosedTime;
                if (!wasOpenWhenPressed && !IsGameAway)
                {
                    // The finger still has to get to the item, which is about as long as the desktop needs.
                    touchPlatform.Prepare();
                    Guard();
                }
            };
            window.ButtonTapped += () => _ = OnTappedAsync();

            // In the window of the prices, since the game covers the regular one.
            window.Held += () =>
            {
                StopPicking();
                OpenFromTouch("/settings/touch");
            };
            window.Aiming += OnButtonAiming;
            window.AimEnded += isLifted => _ = OnButtonAimEndedAsync(isLifted);
            window.Dragging += OnDragging;
            window.Dropped += OnDropped;
            button = window;

            nextButton = new TouchButtonWindow(touchPlatform);
            nextButton.ButtonTapped += () => _ = CheckNextAsync();
            nextButton.Dropped += _ => Refresh();

            buildButton = new TouchButtonWindow(touchPlatform) { State = TouchButtonState.Build };
            buildButton.ButtonTapped += () => OpenFromTouch(lastPage.Page);
            buildButton.Dropped += _ => Refresh();
            buildHud.PageRequested += OpenFromTouch;
            buildHud.Changed += Refresh;
            await buildHud.StartAsync(touchPlatform);
            notices.PageRequested += OpenFromTouch;
            notices.Changed += Refresh;
            await notices.StartAsync(touchPlatform);

            keyboardButton = new TouchButtonWindow(touchPlatform) { State = TouchButtonState.Keyboard };
            keyboardButton.ButtonTapped += () => _ = keyboard.ToggleAsync();

            // It hangs on to the main button, so it can't be dragged away on its own.
            keyboardButton.Dropped += _ => Refresh();

            gameSwitcher = new GameSwitcher(touchPlatform, processProvider, logger);
            gameSwitcher.Changed += Refresh;
            ButtonRoom.GetButtons = GetAllButtons;
            await touchPlatform.TidyAfterGameAsync();
            minimizeButton = new TouchButtonWindow(touchPlatform) { State = TouchButtonState.Minimize };
            minimizeButton.ButtonTapped += () => _ = gameSwitcher.MinimizeAsync();
            minimizeButton.Dropped += _ => Refresh();
            toolsButton = new TouchButtonWindow(touchPlatform) { State = TouchButtonState.Tools };
            toolsButton.ButtonTapped += () => OpenFromTouch("/tools");
            toolsButton.Dropped += _ => Refresh();
            keyboard.Changed += Refresh;
            foreach (var opened in Desktop?.Windows.OfType<StandardWindow>().ToList() ?? [])
            {
                ButtonRoom.MakeRoom(opened);
            }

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

            // The browser is in front of the prices, so it is what the player wants to close.
            if (GetBrowser() is { } browser)
            {
                keyboard.Close();
                browser.Close();
                return;
            }

            if (wasOpenWhenPressed)
            {
                CloseOverlay();
                return;
            }

            if (IsGameAway && gameSwitcher != null)
            {
                await gameSwitcher.ReturnAsync();
                return;
            }

            await StartPickingAsync(isSliding: false);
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

    /// <summary>
    /// Closes the prices and lets the player pick the next item right away.
    /// </summary>
    private async Task CheckNextAsync()
    {
        try
        {
            CloseOverlay();
            await StartPickingAsync(isSliding: false);
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not start picking the next item.");
            StopPicking();
            collector = null;
        }
        finally
        {
            Refresh();
        }
    }

    /// <inheritdoc/>
    public bool IsCollecting => collector != null;

    /// <inheritdoc/>
    void IItemPicker.Start(IItemCollector chosen) => Dispatcher.UIThread.Post(() =>
    {
        collector = chosen;
        hasCollected = false;
        collectedAt = Stopwatch.GetTimestamp();
        if (hasButtons)
        {
            _ = CheckNextAsync();
            return;
        }

        CloseOverlay();
        _ = ShowKeyHintAsync($"Point at {chosen.Items} and press {{0}}, one after the other");
    });

    /// <inheritdoc/>
    async Task IItemPicker.TakeAsync(string? text) => await Dispatcher.UIThread.InvokeAsync(async () =>
    {
        if (collector is not { } current) return;

        collectedAt = Stopwatch.GetTimestamp();
        if (text != null)
        {
            hasCollected = true;
            var answer = await current.AddAsync(text);
            await ShowKeyHintAsync($"{answer}. Done? Press {{0}} on an empty spot");
        }
        else if (hasCollected)
        {
            collector = null;
            hint?.Dismiss();
            OpenFromTouch(current.Page);
        }
        else
        {
            await ShowKeyHintAsync("There was no item. Point at one and press {0}");
        }
    });

    /// <summary>
    /// Shows a message with the key for price checks in it.
    /// </summary>
    private async Task ShowKeyHintAsync(string text)
    {
        var key = await settingsService.GetStringAsync(SettingKeys.KeyOpenPriceCheck);
        ShowHint(text.Replace("{0}", string.IsNullOrEmpty(key) ? "the price check key" : key, StringComparison.Ordinal));
    }

    /// <param name="isSliding">Whether the finger is already on its way from the button to an item.</param>
    private async Task StartPickingAsync(bool isSliding)
    {
        if (platform == null || sheet == null || button == null || GetScreen() is not { } screen)
        {
            return;
        }

        var area = GetArea(screen);
        keyboard.Close();
        state = TouchButtonState.Picking;
        pickingSince = Stopwatch.GetTimestamp();
        isPreparing = true;
        aimTarget = null;
        aimedAt = null;
        try
        {
            button.State = state;
            hint?.Dismiss();
            clipboardReady = PrepareClipboardAsync();
            if (platform.CanCatchTouches)
            {
                // Before anything else, since the next tap would be a click in the game until the sheet is there.
                ShowSheet();
            }

            if (!await WaitForGameAsync())
            {
                collector = null;
                StopPicking();
                ShowHint("Tap into Path of Exile first, then try again.");
                return;
            }

            // With a controller, the game only shows and copies items after it switched to the mouse, and that rearranges its
            // windows. Moving the mouse now lets the player pick the item where it really is. It only trembles where it already is, so
            // it doesn't carry anything through the game.
            var start = GetRestingPlace(area);
            if (!platform.CanCatchTouches)
            {
                await platform.MovePointerAsync(start.X, start.Y, GetDesktopArea());
                await Task.Delay(platform.HasVirtualInput ? 150 : 500);
                if (state != TouchButtonState.Picking)
                {
                    return;
                }

                if (!processProvider.IsPathOfExileInFocus)
                {
                    StopPicking();
                    if (!platform.HasVirtualInput)
                    {
                        ShowHint("KDE asks for a permission. Allow it, then tap the button again.");
                    }

                    return;
                }

                ShowSheet();
                return;
            }

            // The player can be faster than the game.
            if (state == TouchButtonState.Picking)
            {
                pickingSince = Stopwatch.GetTimestamp();
                aimTarget ??= isSliding ? null : start;
                _ = FollowAimAsync();
            }
        }
        finally
        {
            isPreparing = false;
        }

        void ShowSheet()
        {
            coveringSince = 0;
            isGuarding = false;
            sheet.ShowPicking(area, collector is { } waiting ? $"Tap {waiting.Items}, one after the other" : PickingHint, IsHintAtBottom, GetSlotSize(area));
            sheet.Raise();
            RaiseControls();
            pickingSince = Stopwatch.GetTimestamp();
        }
    }

    /// <summary>
    /// Gets where the mouse is, or the middle of the screen when that is unknown or below one of the buttons, where the game wouldn't see it.
    /// </summary>
    private PixelPoint GetRestingPlace(TouchArea screen)
    {
        const int edge = 12;
        var isUsable = platform?.GetPointer() is { } pointer
            && pointer.X > screen.X + edge && pointer.X < screen.Right - edge && pointer.Y > screen.Y + edge && pointer.Y < screen.Bottom - edge
            && !new[] { button, nextButton, buildButton, keyboardButton, minimizeButton, toolsButton }.Any(x => x is { IsVisible: true } && Math.Abs(x.Area.X + x.Area.Width / 2 - pointer.X) < x.Area.Width && Math.Abs(x.Area.Y + x.Area.Height / 2 - pointer.Y) < x.Area.Height);
        return isUsable && platform?.GetPointer() is { } place
            ? new PixelPoint(place.X, place.Y)
            : new PixelPoint(screen.X + screen.Width / 2, screen.Y + screen.Height / 2);
    }

    /// <summary>
    /// Covers the game while the finger is still on the button, since players tap the item faster than the desktop shows the sheet.
    /// </summary>
    private void Guard()
    {
        if (state != TouchButtonState.Ready || coveringSince != 0 || sheet == null || platform is not { CanCatchTouches: true } || GetScreen() is not { } screen)
        {
            return;
        }

        isGuarding = true;
        sheet.ShowEmpty(GetArea(screen));
        sheet.Raise();
        RaiseControls();
    }

    /// <summary>
    /// Takes the sheet away once the prices are there, with their own guard against taps next to them.
    /// </summary>
    private void RefreshCover()
    {
        if (isGuarding && state == TouchButtonState.Ready && button is { IsTouched: false })
        {
            // The touch on the button ended in another way than a tap.
            isGuarding = false;
            sheet?.Hide();
        }

        if (coveringSince == 0 || sheet == null)
        {
            return;
        }

        if (!IsOverlayVisible)
        {
            pricesSince = 0;
        }
        else if (pricesSince == 0)
        {
            // The prices open right where the finger is. Who tapped the item twice or three times would press one of their buttons, and some of them
            // open the browser. So the sheet goes above them until the finger is quiet.
            pricesSince = Stopwatch.GetTimestamp();
            sheet.Raise();
            RaiseControls();
        }

        if (!(IsOverlayVisible && OperatingSystem.IsLinux() && shield is { IsCovering: true }) && Stopwatch.GetElapsedTime(coveringSince) < CoverTimeout) return;
        if (pricesSince != 0 && Stopwatch.GetElapsedTime(sheet.TouchedAt) < QuietPricesTime && Stopwatch.GetElapsedTime(pricesSince) < LongestQuietTime) return;

        var since = coveringSince;
        DispatcherTimer.RunOnce(() =>
        {
            if (coveringSince == since && (pricesSince == 0 || Stopwatch.GetElapsedTime(sheet.TouchedAt) >= QuietPricesTime || Stopwatch.GetElapsedTime(pricesSince) >= LongestQuietTime))
            {
                coveringSince = 0;
                pricesSince = 0;
                sheet.Hide();
            }
        }, TimeSpan.FromMilliseconds(120));
    }

    /// <summary>
    /// How long to wait for the prices before the game can be touched again.
    /// </summary>
    private static readonly TimeSpan CoverTimeout = TimeSpan.FromSeconds(3);

    /// <summary>
    /// How long there must be no more taps before the prices can be tapped, and how long to wait for that at most.
    /// </summary>
    private static readonly TimeSpan QuietPricesTime = TimeSpan.FromMilliseconds(400);

    private static readonly TimeSpan LongestQuietTime = TimeSpan.FromSeconds(2);

    private const string PickingHint = "Tap an item, or slide until the game shows it";

    private void StopPicking()
    {
        if (state == TouchButtonState.Picking)
        {
            state = TouchButtonState.Ready;
            _ = RestoreClipboardAsync();
            if (collector is { } done)
            {
                collector = null;
                OpenFromTouch(done.Page);
            }
        }

        if (sheet is { IsVisible: true })
        {
            coveringSince = 0;
            sheet.OpenHole(null);
            sheet.Hide();
        }
    }

    /// <summary>
    /// How big an item of one slot is in the inventory. The game scales with the height of the screen.
    /// </summary>
    private static int GetSlotSize(TouchArea screen) => (int)(screen.Height * 52.7 / 1080);

    private void OnAimed(PixelPoint target)
    {
        pickingSince = Stopwatch.GetTimestamp();
        aimTarget = target;
    }

    /// <summary>
    /// Keeps the mouse where the player aims, so the game shows the item before the finger is lifted.
    /// </summary>
    private async Task FollowAimAsync()
    {
        if (isFollowingAim || aim == null)
        {
            return;
        }

        isFollowingAim = true;
        try
        {
            if (platform != null)
            {
                await platform.PrepareAsync();
            }

            while (state == TouchButtonState.Picking)
            {
                if (aimTarget is { } target && target != aimedAt)
                {
                    await PointAtAsync(target);
                    if (!IsFingerDown && sheet != null)
                    {
                        // The game has seen the mouse. No finger holds the other ones on the sheet now, so nothing stays open.
                        sheet.OpenHole(null);
                    }
                }
                else
                {
                    await Task.Delay(8);
                }
            }
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not move the mouse to the finger.");
        }
        finally
        {
            isFollowingAim = false;
        }
    }

    private bool IsFingerDown => sheet is { IsTouched: true } || button is { IsTouched: true };

    private async Task PointAtAsync(PixelPoint target)
    {
        if (aim == null || GetScreen() is not { } screen)
        {
            return;
        }

        if (!await aim.PointAtAsync(target, GetSlotSize(GetArea(screen)) * 3 / 2, () => IsFingerDown, GetDesktopArea()))
        {
            aimedAt = null;
            return;
        }

        if (aimedAt is not { } last || Point.Distance(new Point(last.X, last.Y), new Point(target.X, target.Y)) > 6)
        {
            aimedSince = Stopwatch.GetTimestamp();
        }

        aimedAt = target;
    }

    private async Task CheckAsync(PixelPoint position)
    {
        if (state != TouchButtonState.Picking || platform == null || sheet == null || GetScreen() is not { } screen)
        {
            return;
        }

        if (button?.HitArea.Contains(position.X, position.Y) == true)
        {
            StopPicking();
            Refresh();
            return;
        }

        state = TouchButtonState.Checking;
        Refresh();
        try
        {
            string? text;
            if (platform.CanCatchTouches)
            {
                sheet.ShowChecking(position);
                text = await CopyTappedAsync(platform, sheet, position);
            }
            else
            {
                sheet.Hide();
                await Task.Delay(SheetDelay);
                text = await CopyItemAsync(platform, position);
            }

            if (text != null && collector is { } current)
            {
                var answer = await current.AddAsync(text);
                clipboardReady = clipboardProvider.SetText(ClipboardPlaceholder);
                PickAgain(GetArea(screen), $"{answer}. Tap the next item, or the orange button when done");
            }
            else if (text != null)
            {
                logger.LogInformation("[Touch] Copied an item.");
                sheet.OpenHole(null);
                if (sheet.IsVisible)
                {
                    coveringSince = Stopwatch.GetTimestamp();
                }

                scopedCacheProvider.Clear();
                OpenFromTouch($"/item/{text.EncodeBase64Url()}");
                _ = RestoreClipboardAsync();
                state = TouchButtonState.Ready;
            }
            else if (platform.HasVirtualInput)
            {
                PickAgain(GetArea(screen));
            }
            else
            {
                sheet.Hide();
                OpenFromTouch("/item/copy-failed");
                state = TouchButtonState.Ready;
            }
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] The price check failed.");
            collector = null;
            sheet.OpenHole(null);
            sheet.Hide();
            state = TouchButtonState.Ready;
            ShowHint("The price check failed. The logs have the details.");
        }
        finally
        {
            Refresh();
        }
    }

    /// <summary>
    /// After a miss, the player can tap again without going back to the button.
    /// </summary>
    private void PickAgain(TouchArea screen, string message = "The game shows no item there. Tap its middle, or slide until you see it.")
    {
        state = TouchButtonState.Picking;
        pickingSince = Stopwatch.GetTimestamp();
        aimTarget = null;
        aimedAt = null;
        sheet?.ShowPicking(screen, message, IsHintAtBottom, GetSlotSize(screen));
        _ = FollowAimAsync();
    }

    /// <summary>
    /// Copies the item a finger tapped, and only that one: the slot next to it would be the price of something else.
    /// </summary>
    /// <remarks>
    /// The game takes a click with Ctrl as an order to sell or move the item. So before Ctrl goes down, the sheet closes over the mouse.
    /// The game keeps showing the item, since it never hears that the mouse left.
    /// </remarks>
    private async Task<string?> CopyTappedAsync(ITouchPlatform touchPlatform, TouchSheetWindow cover, PixelPoint target)
    {
        await touchPlatform.PrepareAsync();
        while (isFollowingAim)
        {
            await Task.Delay(5);
        }

        await clipboardReady;
        if (!await WaitForGameAsync())
        {
            return null;
        }

        using var copying = touchPlatform.BeginTouchCopy();
        foreach (var (hover, wait, isOpen) in Attempts)
        {
            if (isOpen && copiesFromAfar)
            {
                break;
            }

            for (var retry = 0; retry < 3 && (retry == 0 ? target != aimedAt || hover != FirstHover : aimedAt == null); retry++)
            {
                await WaitForQuietAsync(cover);
                await PointAtAsync(target);
            }

            if (!isOpen)
            {
                cover.OpenHole(null);
            }

            var rest = TimeSpan.FromMilliseconds(hover) - Stopwatch.GetElapsedTime(aimedSince);
            await Task.Delay(rest > HoleDelay ? rest : HoleDelay);

            // With Alt, the game also writes down the tiers. The second try is without it, for players who use these keys for something else.
            var isDetailed = IsCopyingDetails && hover == FirstHover;

            // On another thread, since it holds the keys for a moment.
            await Task.Run(() => inputProvider.PressKey(isDetailed ? "Ctrl+Alt+C" : "Ctrl+C"));
            if (await WaitForItemAsync(TimeSpan.FromMilliseconds(wait)) is { } text)
            {
                copiesFromAfar |= !isOpen;
                missedDetails = isDetailed || text.Contains('{') ? 0 : missedDetails + 1;
                return text;
            }
        }

        return await WaitForItemAsync(TimeSpan.FromMilliseconds(300));
    }

    /// <summary>
    /// Waits until a hasty player stops tapping. Usually the mouse is on the item before the finger is lifted, and this isn't needed. When it
    /// isn't, the sheet has to open for it for a moment, and the next tap could go through there.
    /// </summary>
    private static async Task WaitForQuietAsync(TouchSheetWindow cover)
    {
        var start = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(cover.TouchedAt) < QuietTime && Stopwatch.GetElapsedTime(start) < QuietTime * 6)
        {
            await Task.Delay(10);
        }
    }

    private static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(320);

    private const int FirstHover = 130;

    /// <summary>
    /// How long the desktop gets to close the sheet over the mouse before Ctrl goes down.
    /// </summary>
    private static readonly TimeSpan HoleDelay = TimeSpan.FromMilliseconds(20);

    /// <summary>
    /// How many items in a row only came without their tiers. After a few, the game doesn't seem to know these keys, and trying them first only takes time.
    /// </summary>
    private int missedDetails;

    private bool hasDetailedCopy;

    private bool IsCopyingDetails => hasDetailedCopy && missedDetails < 4;

    /// <summary>
    /// How long the mouse rests on the item, and how long to wait for the copy, in milliseconds. The later tries are for a game that was
    /// too busy for the first. The last one leaves the few pixels below the mouse open, for a game that doesn't copy otherwise. It is
    /// skipped as soon as the game did.
    /// </summary>
    private static readonly (int Hover, int Wait, bool IsOpen)[] Attempts = [(FirstHover, 280, false), (240, 380, false), (240, 380, true)];

    private async Task<string?> WaitForItemAsync(TimeSpan time)
    {
        var start = Stopwatch.GetTimestamp();
        while (true)
        {
            var text = await clipboardProvider.GetText();
            if (!string.IsNullOrWhiteSpace(text) && text != ClipboardPlaceholder)
            {
                return text;
            }

            if (Stopwatch.GetElapsedTime(start) >= time)
            {
                return null;
            }

            await Task.Delay(25);
        }
    }

    /// <summary>
    /// Replaces what is in the clipboard while an item is picked, to notice the copied item. Done early, since the game takes
    /// a moment to notice, and would otherwise overwrite its own copy with this.
    /// </summary>
    private async Task PrepareClipboardAsync()
    {
        try
        {
            var text = await clipboardProvider.GetText();
            if (text != ClipboardPlaceholder)
            {
                clipboardBefore = text;
            }

            await clipboardProvider.SetText(ClipboardPlaceholder);
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not prepare the clipboard.");
        }
    }

    private async Task RestoreClipboardAsync()
    {
        try
        {
            await clipboardReady;
            if (!string.IsNullOrEmpty(clipboardBefore) && await settingsService.GetBoolAsync(SettingKeys.RetainClipboard))
            {
                await clipboardProvider.SetText(clipboardBefore);
            }
            else if (await clipboardProvider.GetText() == ClipboardPlaceholder)
            {
                // Nothing was copied, so the placeholder would be what the player pastes next.
                await clipboardProvider.SetText(clipboardBefore);
            }
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not restore the clipboard.");
        }
    }

    /// <summary>
    /// Where the touches can't be caught, the sheet has to be gone before the mouse reaches the game.
    /// </summary>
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

    #region Sliding from the button

    /// <summary>
    /// The finger slides from the button to an item in one go.
    /// </summary>
    private void OnButtonAiming(PixelPoint finger, double slid)
    {
        if (GetScreen() is not { } screen || sheet == null)
        {
            return;
        }

        if (state == TouchButtonState.Ready && slidingStart is not { IsCompleted: false })
        {
            slidingStart = StartPickingAsync(isSliding: true);
        }

        var area = GetArea(screen);
        var target = TouchAim.GetTarget(new Point((finger.X - area.X) / screen.Scaling, (finger.Y - area.Y) / screen.Scaling), slid, area.Height / screen.Scaling);
        slidingTarget = new PixelPoint(area.X + (int)(target.X * screen.Scaling), area.Y + (int)(target.Y * screen.Scaling));
        if (state == TouchButtonState.Picking && sheet.IsVisible)
        {
            sheet.ShowTarget(slidingTarget);
            OnAimed(slidingTarget);
        }
    }

    private async Task OnButtonAimEndedAsync(bool isLifted)
    {
        try
        {
            if (slidingStart is { } start)
            {
                await start;
                slidingStart = null;
            }

            if (isLifted)
            {
                await CheckAsync(slidingTarget);
            }
            else
            {
                StopPicking();
            }
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not pick the item the finger slid to.");
            StopPicking();
        }
        finally
        {
            Refresh();
        }
    }

    #endregion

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

    /// <inheritdoc/>
    Task IPlayerScreen.MakeRoomAsync() => Dispatcher.UIThread.InvokeAsync(async () =>
    {
        if (!IsOverlayVisible)
        {
            return;
        }

        hasMadeRoom = true;
        CloseOverlay();

        // A game in fullscreen would stay in front of the new window.
        if (gameSwitcher != null && await WaitForGameAsync())
        {
            await gameSwitcher.MinimizeAsync();
        }
    });

    /// <inheritdoc/>
    void IPlayerScreen.ComeBack(string page) => Dispatcher.UIThread.Post(() =>
    {
        if (!hasMadeRoom)
        {
            return;
        }

        hasMadeRoom = false;
        OpenFromTouch(page);
    });

    #region Typing in the game

    /// <summary>
    /// How long the game gets to notice a new text in the clipboard. Wine copies it in the background, and pastes the one before it when it is asked too early.
    /// </summary>
    private static readonly TimeSpan ClipboardDelay = TimeSpan.FromMilliseconds(180);

    /// <summary>
    /// How long a key is held, and how long the next one waits, so that the game sees them at a low frame rate too.
    /// </summary>
    private static readonly TimeSpan KeyDelay = TimeSpan.FromMilliseconds(35);

    private const ushort FindCode = 33;

    private const ushort EnterCode = 28;

    /// <inheritdoc/>
    Task<bool> IGameTyper.SearchAsync(string text) => TypeInGameAsync(text, [(FindCode, true), (TouchKeyboardLayout.PasteCode, true)], hasKeyboard: false);

    /// <inheritdoc/>
    Task<bool> IGameTyper.ChatAsync(string message, bool isSent)
    {
        // What is left in the line of the chat, like the name of the last player who was written to, would end up in the message.
        List<(ushort Code, bool WithControl)> keys = [(EnterCode, false), (TouchKeyboardLayout.SelectAllCode, true), (TouchKeyboardLayout.BackspaceCode, false), (TouchKeyboardLayout.PasteCode, true)];
        if (isSent)
        {
            keys.Add((EnterCode, false));
        }

        return TypeInGameAsync(message, keys, hasKeyboard: !isSent);
    }

    /// <summary>
    /// Goes back to the game, pastes a text there with the keys of the on-screen keyboard, and gives the clipboard back.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="keys">The keys, with Ctrl or without.</param>
    /// <param name="hasKeyboard">Whether the player goes on typing.</param>
    private Task<bool> TypeInGameAsync(string text, IReadOnlyList<(ushort Code, bool WithControl)> keys, bool hasKeyboard) => Dispatcher.UIThread.InvokeAsync(async () =>
    {
        try
        {
            if (platform == null || state != TouchButtonState.Ready)
            {
                return false;
            }

            var before = await settingsService.GetBoolAsync(SettingKeys.RetainClipboard) ? await clipboardProvider.GetText() : null;
            await clipboardProvider.SetText(text);
            isTyping = true;
            await platform.PrepareAsync();

            var wasOverlayOpen = IsOverlayVisible;
            if (IsGameAway && gameSwitcher != null)
            {
                await gameSwitcher.ReturnAsync();
            }

            CloseOverlay();
            if (!await WaitForGameAsync())
            {
                if (wasOverlayOpen)
                {
                    ShowHint("It is copied. Tap into Path of Exile and paste it with the keyboard.");
                }

                return false;
            }

            // The search of the game has the same key as the hotkey that searches for an item.
            inputProvider.Disable();
            await platform.PauseHotkeysAsync(isPaused: true);
            try
            {
                await Task.Delay(ClipboardDelay);
                foreach (var (code, withControl) in keys)
                {
                    // The player can leave the game at any moment, and the rest would be typed into another program.
                    if (!processProvider.IsPathOfExileInFocus)
                    {
                        return false;
                    }

                    await PressAsync(platform, code, withControl);
                }

                // The hotkeys hear about a key a little later than the game.
                await Task.Delay(ClipboardDelay);
            }
            finally
            {
                await platform.PauseHotkeysAsync(isPaused: false);
                inputProvider.Enable();
            }

            if (hasKeyboard && !keyboard.IsOpen)
            {
                await keyboard.ToggleAsync();
            }

            if (!string.IsNullOrEmpty(before))
            {
                await Task.Delay(ClipboardDelay * 2);
                await clipboardProvider.SetText(before);
            }

            return true;
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not type in the game.");
            return false;
        }
        finally
        {
            isTyping = false;
            Refresh();
        }
    });

    private static async Task PressAsync(ITouchPlatform touchPlatform, ushort code, bool withControl)
    {
        try
        {
            if (withControl)
            {
                touchPlatform.SetKey(TouchKeyboardLayout.ControlCode, true);
                await Task.Delay(KeyDelay);
            }

            touchPlatform.SetKey(code, true);
            await Task.Delay(KeyDelay);
        }
        finally
        {
            touchPlatform.SetKey(code, false);
            if (withControl)
            {
                touchPlatform.SetKey(TouchKeyboardLayout.ControlCode, false);
            }
        }

        await Task.Delay(KeyDelay);
    }

    #endregion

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
            // Sidekick leaves the focus to the game while it shows prices. A game that locks the mouse then also gets the first tap on them, so after a
            // price check with a finger, the prices take the focus right away.
            _ = windowFocus.TakeAsync(opened);
        }
        else if (isOverlayFromTouch && !IsOverlayVisible && Stopwatch.GetElapsedTime(touchCheckAt) > TimeSpan.FromSeconds(5))
        {
            isOverlayFromTouch = false;
        }

        wasOverlayVisible = IsOverlayVisible;
    }

    /// <summary>
    /// Gets the window with a page of another site, or null.
    /// </summary>
    private static Window? GetBrowser() => Desktop?.Windows.LastOrDefault(x => x is GuideBrowserWindow { IsVisible: true } or BrowserWindow { IsVisible: true });

    /// <summary>
    /// Shields the page that is in front. When another program is, like a window to choose a file, the page must not take its touches.
    /// </summary>
    private void RefreshShield()
    {
        if (!OperatingSystem.IsLinux() || shield == null)
        {
            return;
        }

        var window = GetBrowser() ?? (IsOverlayVisible ? overlay : null);
        var page = window?.FindControl<SidekickWebView>("WebView");
        if (window == null || page == null || !window.IsVisible || (!processProvider.IsSidekickInFocus && !processProvider.IsPathOfExileInFocus))
        {
            shield.Uncover();
            return;
        }

        shield.Cover(window, page);
    }

    /// <summary>
    /// A caught touch doesn't focus the page like a regular one does.
    /// </summary>
    private void FocusPage()
    {
        if (!processProvider.IsSidekickInFocus && overlay is { IsVisible: true } window && window.TryGetPlatformHandle() is { } handle)
        {
            platform?.Activate(handle.Handle, handle.HandleDescriptor);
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
    /// Keeps the button where the player put it. Windows open next to it, see <see cref="ButtonRoom"/>. Only while there is one that is too
    /// wide for that, the button goes to the edge of the screen. That place doesn't depend on where the window is, so the button never
    /// moves together with a window.
    /// </summary>
    private TouchArea StepAside(TouchArea screen, TouchArea place, double scaling)
    {
        BaseWindow? window = IsOverlayVisible ? overlay : Desktop?.Windows.OfType<StandardWindow>().LastOrDefault(candidate => candidate is { IsVisible: true, IsActive: true });
        if (window == null || ButtonRoom.Fits(screen, place, (int)((window.FrameSize ?? window.ClientSize).Width * window.DesktopScaling), scaling))
        {
            return place;
        }

        var gap = (int)(8 * scaling);
        var isLeft = place.X + place.Width / 2 < screen.X + screen.Width / 2;
        return place with { X = isLeft ? screen.X + gap : screen.Right - place.Width - gap };
    }

    /// <summary>
    /// Gets the place of the button together with the smaller ones below or above it.
    /// </summary>
    private TouchArea? GetAllButtons(Screen screen)
    {
        if (!hasButtons || button == null)
        {
            return null;
        }

        var place = GetButtonArea(screen);
        var others = SmallButtonCount * ((int)(SmallButtonGap * screen.Scaling) + place.Width * 4 / 5);
        return place.Bottom + others <= screen.Bounds.Bottom
            ? place with { Height = place.Height + others }
            : place with { Y = place.Y - others, Height = place.Height + others };
    }

    private void RaiseControls()
    {
        button?.Raise();
        nextButton?.Raise();
        buildButton?.Raise();
        keyboardButton?.Raise();
        minimizeButton?.Raise();
        toolsButton?.Raise();
        keyboard.Raise();
    }

    #endregion

    #region Small buttons

    /// <summary>
    /// Shows the smaller buttons below the main one, or above it at the bottom of the screen: the next price check while there
    /// are prices, the build, the keyboard and the one to minimize the game. Not while an item is picked, since that is one thing less to hit by accident.
    /// </summary>
    private void RefreshSmallButtons(Screen screen, TouchButtonWindow main)
    {
        var isInSidekick = IsOverlayVisible || processProvider.IsSidekickInFocus;
        var isReady = state == TouchButtonState.Ready && !main.IsTouched;

        // Each has its own place, so none of them moves when another one hides. The next price check and the one to minimize are never
        // there together.
        Refresh(buildButton, 0, isReady && !IsGameAway);
        if (keyboardButton != null)
        {
            keyboardButton.State = keyboard.IsOpen ? TouchButtonState.KeyboardOpen : TouchButtonState.Keyboard;
        }

        Refresh(keyboardButton, 1, isReady && ((isKeyboardInGame && !IsGameAway) || isInSidekick || keyboard.IsOpen));

        // Only for players who want it, so the others keep their places.
        Refresh(toolsButton, 2, isReady && hasToolsButton && !IsGameAway);

        // The last place, as far away as possible from the button that is used all the time.
        Refresh(nextButton, SmallButtonCount - 1, isReady && IsOverlayVisible);
        Refresh(minimizeButton, SmallButtonCount - 1, isReady && canMinimize && processProvider.IsPathOfExileInFocus && !IsOverlayVisible && !keyboard.IsOpen);

        void Refresh(TouchButtonWindow? small, int slot, bool isShown)
        {
            if (small == null || small.IsTouched)
            {
                return;
            }

            if (!isShown)
            {
                if (small.IsVisible)
                {
                    small.Hide();
                }

                return;
            }

            var area = GetArea(screen);
            var pixels = main.Area.Width * 4 / 5;
            var gap = (int)(SmallButtonGap * screen.Scaling);
            var step = slot * (pixels + gap);
            var isBelow = main.Area.Bottom + SmallButtonCount * (gap + pixels) <= area.Bottom;
            var y = isBelow ? main.Area.Bottom + gap + step : main.Area.Y - gap - pixels - step;
            var wasVisible = small.IsVisible;
            small.IdleOpacity = opacity;
            small.ShowAt(new TouchArea(main.Area.X + (main.Area.Width - pixels) / 2, y, pixels, pixels));
            if (!wasVisible)
            {
                small.Raise();
            }
        }
    }

    private const double SmallButtonGap = 16;

    /// <summary>
    /// How many places there are for small buttons.
    /// </summary>
    private int SmallButtonCount => hasToolsButton ? 4 : 3;

    private void HideSmallButtons()
    {
        foreach (var small in new[] { nextButton, buildButton, keyboardButton, minimizeButton, toolsButton })
        {
            if (small is { IsVisible: true, IsTouched: false })
            {
                small.Hide();
            }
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

        if (state == TouchButtonState.Picking)
        {
            StopPicking();
        }

        coveringSince = 0;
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
        if (!keys.Any(key => key is ToolSettingKeys.DetailedCopy or ToolSettingKeys.ToolsButton || TouchSettingKeys.Defaults.ContainsKey(key) || NoticeSettingKeys.Defaults.ContainsKey(key) || DesktopSettingKeys.Defaults.ContainsKey(key)))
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

                await buildHud.LoadSettingsAsync();
                await notices.LoadSettingsAsync();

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
        hasButtons = await touchMode.IsOnAsync();
        isKeyboardInGame = await settingsService.GetBoolAsync(TouchSettingKeys.KeyboardInGame);
        canMinimize = await settingsService.GetBoolAsync(TouchSettingKeys.MinimizeButton);
        hasToolsButton = await settingsService.GetBoolAsync(ToolSettingKeys.ToolsButton);
        hasDetailedCopy = await settingsService.GetBoolAsync(ToolSettingKeys.DetailedCopy);
        missedDetails = 0;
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
