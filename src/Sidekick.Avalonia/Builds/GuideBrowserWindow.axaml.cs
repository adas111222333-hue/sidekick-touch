using System.Text.Json;
using Avalonia.Threading;
using Sidekick.Avalonia.Controls;
using Sidekick.Avalonia.Touch;
using Sidekick.Builds.Import;
using Sidekick.Modules.Builds;
using Sidekick.Modules.Builds.Characters;

namespace Sidekick.Avalonia.Builds;

/// <summary>
/// A browser to look for a build guide or the player's character, with a button to use the one that is open. The page is loaded
/// like in any other browser, and only read when the player asks for it. Signing in happens on the real sites, and the app
/// doesn't look at it.
/// </summary>
public partial class GuideBrowserWindow : BaseWindow
{
    private const int WIDTH = 1040;
    private const int HEIGHT = 690;

    private const string BuildHint = "Open a build, then tap the button on the right.";

    private const string CharacterHint = "Tap \"All Characters\", search yours by name and open it. Not there? Connect your account once with \"Add Your Characters\".";

    /// <summary>
    /// How long to wait for the page to hand over its data.
    /// </summary>
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long a page may take to load again until its build is there.
    /// </summary>
    private static readonly TimeSpan ReloadTimeout = TimeSpan.FromSeconds(12);

    /// <summary>
    /// The same for a page that is read without a tap, which starts long before the page is there.
    /// </summary>
    private static readonly TimeSpan FirstLoadTimeout = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan ReloadDelay = TimeSpan.FromSeconds(1.5);

    private static readonly TimeSpan AddressInterval = TimeSpan.FromMilliseconds(700);

    /// <summary>
    /// How often to look whether the player is through with the security check of a site.
    /// </summary>
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(2.5);

    /// <summary>
    /// After this time, the check probably doesn't accept a browser inside of an app.
    /// </summary>
    private static readonly TimeSpan CheckPatience = TimeSpan.FromSeconds(20);

    private readonly Uri start;

    private readonly TaskCompletionSource<BrowsedPage?> completion;

    private readonly IGuideImporter importer;

    private readonly ILogger<GuideBrowserWindow> logger;

    /// <summary>
    /// Sites like Mobalytics change the page without loading a new one, so the address is looked up regularly.
    /// </summary>
    private readonly DispatcherTimer addressTimer = new() { Interval = AddressInterval };

    private readonly bool isForCharacter;

    /// <summary>
    /// Since when the site checks that the player is human, or null when it doesn't.
    /// </summary>
    private DateTime? checkedSince;

    private bool isStuck;

    private string? address;

    private bool isReading;

    private bool readAtOnce;

    public GuideBrowserWindow(Uri start, bool readAtOnce, TaskCompletionSource<BrowsedPage?> completion)
        : base(HEIGHT, WIDTH, "GuideBrowserWindow")
    {
        this.start = start;
        this.readAtOnce = readAtOnce;
        this.completion = completion;
        importer = ServiceProvider.GetRequiredService<IGuideImporter>();
        logger = ServiceProvider.GetRequiredService<ILogger<GuideBrowserWindow>>();

        InitializeComponent();
        isForCharacter = importer.IsCharacterUrl(start.AbsoluteUri) || start.AbsoluteUri == importer.BrowseCharactersUrl;
        Title = isForCharacter ? "Find your character" : "Find a build";
        Hint.Text = GetHint();
        FollowButton.Content = GetButtonText(isForCharacter);
        BackButton.Click += (_, _) => _ = RunAsync("history.back()");
        ReloadButton.Click += (_, _) => _ = RunAsync("location.reload()");
        KeyboardButton.Click += (_, _) => _ = ServiceProvider.GetRequiredService<TouchKeyboard>().ToggleAsync();
        FollowButton.Click += (_, _) =>
        {
            if (isStuck)
            {
                GoAnotherWay();
                return;
            }

            _ = FollowAsync(ReloadTimeout);
        };

        // Signing in can ask for a second window. There is only this one.
        WebView.NewWindowRequested += (_, args) =>
        {
            args.Handled = true;
            if (args.Request is { } request)
            {
                WebView.Navigate(request);
            }
        };
        addressTimer.Tick += (_, _) => _ = UpdateAddressAsync();
    }

    /// <inheritdoc/>
    protected override TimeSpan? ReleaseDelay => TimeSpan.Zero;

    /// <inheritdoc/>
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        _ = Dispatcher.InvokeAsync(async () =>
        {
            try
            {
                WebView.Navigate(start);
                WebView.IsVisible = true;
                Activate();
                addressTimer.Start();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "[Builds] Could not open the browser.");
                Finish(new BrowsedPage(new GuideImportResult(ImportStatus.Failed, null, "The browser in the app could not be opened. Paste the link instead."), null));
            }

            await NormalizeView();
        }, DispatcherPriority.ApplicationIdle);
    }

    /// <inheritdoc/>
    protected override void OnClosed(EventArgs e)
    {
        addressTimer.Stop();
        ServiceProvider.GetRequiredService<TouchKeyboard>().Close();
        completion.TrySetResult(null);
        base.OnClosed(e);
    }

    private async Task UpdateAddressAsync()
    {
        if (isReading)
        {
            return;
        }

        if (await IsCheckingAsync())
        {
            ShowCheck();
            return;
        }

        if (checkedSince != null)
        {
            checkedSince = null;
            isStuck = false;
            addressTimer.Interval = AddressInterval;
            Hint.Text = GetHint();
        }

        address = await RunAsync("location.href");
        var isCharacter = importer.IsCharacterUrl(address);
        FollowButton.IsEnabled = isCharacter || importer.IsGuideUrl(address);
        if (!FollowButton.IsEnabled)
        {
            return;
        }

        FollowButton.Content = GetButtonText(isCharacter);
        if (readAtOnce)
        {
            readAtOnce = false;
            await FollowAsync(FirstLoadTimeout);
        }
    }

    private string GetHint() => readAtOnce ? "Loading the page..." : isForCharacter ? CharacterHint : BuildHint;

    /// <summary>
    /// Whether the page is a security check instead of the real one. That is between the player and the site, so nothing else is
    /// done with the page until it is over.
    /// </summary>
    private async Task<bool> IsCheckingAsync() => await RunAsync("window._cf_chl_opt ? 'check' : 'page'") == "check";

    private void ShowCheck()
    {
        address = null;
        addressTimer.Interval = CheckInterval;
        checkedSince ??= DateTime.UtcNow;
        isStuck = DateTime.UtcNow - checkedSince > CheckPatience;
        FollowButton.IsEnabled = isStuck;
        FollowButton.Content = isStuck ? "Another way" : GetButtonText(isForCharacter);
        Hint.Text = isStuck
            ? "Still here? This check often doesn't accept browsers inside of apps. There is another way."
            : "The site wants to know that you're human. Do what it says, I'll wait.";
    }

    /// <summary>
    /// Helps the player out when the security check of the site never ends.
    /// </summary>
    private void GoAnotherWay()
    {
        if (isForCharacter)
        {
            _ = ServiceProvider.GetRequiredService<CharacterCodeWatcher>().StartAsync();
            Close();
            return;
        }

        Finish(new BrowsedPage(new GuideImportResult(ImportStatus.Failed, null, "The security check of the site didn't accept the browser in the app. Open the build in your normal browser, download it there as a file for the Build Planner, and open that file here.", start.AbsoluteUri), null));
    }

    private static string GetButtonText(bool isCharacter) => isCharacter ? "This is my character" : "Follow this build";

    private async Task FollowAsync(TimeSpan patience)
    {
        if (isReading || address is not { } url)
        {
            return;
        }

        isReading = true;
        FollowButton.IsEnabled = false;
        Hint.Text = importer.IsCharacterUrl(url) ? "Reading your character..." : "Reading the build...";
        try
        {
            var result = await ReadAsync(url);
            if (GetStatus(result) == ImportStatus.NeedsReload)
            {
                // The site changed pages by itself, and the data of a build only comes with a page that was loaded directly.
                await RunAsync("location.reload()");
                await Task.Delay(ReloadDelay);
            }

            var giveUp = DateTime.UtcNow + patience;
            while (GetStatus(result) is ImportStatus.NeedsReload or ImportStatus.NoGuideOnPage && DateTime.UtcNow < giveUp)
            {
                await Task.Delay(ReloadDelay);
                if (await IsCheckingAsync())
                {
                    // It is read again as soon as the player is through.
                    readAtOnce = true;
                    return;
                }

                result = await ReadAsync(url);
            }

            if (GetStatus(result) == ImportStatus.Success)
            {
                Finish(result);
                return;
            }

            Hint.Text = result.Guide?.Message ?? result.Character?.Message;
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Builds] Could not read the page.");
            Hint.Text = "This page could not be read. Try again, or open another one.";
        }
        finally
        {
            isReading = false;
            FollowButton.IsEnabled = true;
        }
    }

    /// <summary>
    /// Asks the page for its data. The script may need a moment, and the web view can't wait for it, so it leaves the answer in
    /// the page and this picks it up.
    /// </summary>
    private async Task<BrowsedPage> ReadAsync(string url)
    {
        var script = importer.IsCharacterUrl(url) ? importer.CharacterScript : importer.PageScript;
        await RunAsync($"window.__sidekickGuide = null; Promise.resolve().then(() => ({script})).then(x => window.__sidekickGuide = x ?? '', () => window.__sidekickGuide = ''); 0");
        var start = DateTime.UtcNow;
        while (DateTime.UtcNow - start < ReadTimeout)
        {
            await Task.Delay(150);
            if (await RunAsync("window.__sidekickGuide === null ? 'waiting' : 'ready'") != "ready")
            {
                continue;
            }

            var content = await RunAsync("window.__sidekickGuide");
            return await Task.Run(() => importer.IsCharacterUrl(url)
                                      ? new BrowsedPage(null, importer.ImportCharacterPage(url, content ?? string.Empty))
                                      : new BrowsedPage(importer.ImportPage(url, content ?? string.Empty), null));
        }

        return new BrowsedPage(new GuideImportResult(ImportStatus.Failed, null, "The page took too long. Wait until it is loaded, then try again.", url), null);
    }

    private static ImportStatus? GetStatus(BrowsedPage page) => page.Guide?.Status ?? page.Character?.Status;

    private async Task<string?> RunAsync(string script)
    {
        try
        {
            var result = await WebView.InvokeScript(script);
            return Unquote(result);
        }
        catch (Exception e)
        {
            logger.LogDebug(e, "[Builds] The page did not run a script.");
            return null;
        }
    }

    /// <summary>
    /// Some web views return texts the way JSON writes them, others as they are.
    /// </summary>
    private static string? Unquote(string? result)
    {
        if (result is not ['"', .., '"'])
        {
            return result;
        }

        try
        {
            return JsonSerializer.Deserialize<string>(result);
        }
        catch (JsonException)
        {
            return result;
        }
    }

    private void Finish(BrowsedPage result)
    {
        completion.TrySetResult(result);
        Close();
    }
}
