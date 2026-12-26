using System.Text.Json;
using Avalonia.Threading;
using Sidekick.Avalonia.Controls;
using Sidekick.Avalonia.Touch;
using Sidekick.Builds.Import;

namespace Sidekick.Avalonia.Builds;

/// <summary>
/// A browser to look for a build guide, with a button to follow the one that is open. The page is loaded like in any other
/// browser, and only read when the player asks for it.
/// </summary>
public partial class GuideBrowserWindow : BaseWindow
{
    private const int WIDTH = 1040;
    private const int HEIGHT = 690;

    private const string DefaultHint = "Open a build, then tap the button on the right.";

    /// <summary>
    /// How long to wait for the page to hand over its data.
    /// </summary>
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(20);

    /// <summary>
    /// How long a page may take to load again until its build is there.
    /// </summary>
    private static readonly TimeSpan ReloadTimeout = TimeSpan.FromSeconds(12);

    private static readonly TimeSpan ReloadDelay = TimeSpan.FromSeconds(1.5);

    private readonly Uri start;

    private readonly TaskCompletionSource<GuideImportResult?> completion;

    private readonly IGuideImporter importer;

    private readonly ILogger<GuideBrowserWindow> logger;

    /// <summary>
    /// Sites like Mobalytics change the page without loading a new one, so the address is looked up regularly.
    /// </summary>
    private readonly DispatcherTimer addressTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };

    private string? address;

    private bool isReading;

    public GuideBrowserWindow(Uri start, TaskCompletionSource<GuideImportResult?> completion)
        : base(HEIGHT, WIDTH, "GuideBrowserWindow")
    {
        this.start = start;
        this.completion = completion;
        importer = ServiceProvider.GetRequiredService<IGuideImporter>();
        logger = ServiceProvider.GetRequiredService<ILogger<GuideBrowserWindow>>();

        InitializeComponent();
        Title = "Find a build";
        Hint.Text = DefaultHint;
        BackButton.Click += (_, _) => _ = RunAsync("history.back()");
        ReloadButton.Click += (_, _) => _ = RunAsync("location.reload()");
        KeyboardButton.Click += (_, _) => _ = ServiceProvider.GetRequiredService<TouchKeyboard>().ToggleAsync();
        FollowButton.Click += (_, _) => _ = FollowAsync();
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
                Finish(new GuideImportResult(ImportStatus.Failed, null, "The browser in the app could not be opened. Paste the link of the build instead."));
            }

            await NormalizeView();
        }, DispatcherPriority.ApplicationIdle);
    }

    /// <inheritdoc/>
    protected override void OnClosed(EventArgs e)
    {
        addressTimer.Stop();
        completion.TrySetResult(null);
        base.OnClosed(e);
    }

    private async Task UpdateAddressAsync()
    {
        if (isReading)
        {
            return;
        }

        address = await RunAsync("location.href");
        FollowButton.IsEnabled = importer.IsGuideUrl(address);
    }

    private async Task FollowAsync()
    {
        if (isReading || address is not { } url)
        {
            return;
        }

        isReading = true;
        FollowButton.IsEnabled = false;
        Hint.Text = "Reading the build...";
        try
        {
            var result = await ReadAsync(url);
            if (result.Status == ImportStatus.NeedsReload)
            {
                // The site changed pages by itself, and the data of a build only comes with a page that was loaded directly.
                await RunAsync("location.reload()");
                await Task.Delay(ReloadDelay);
            }

            var giveUp = DateTime.UtcNow + ReloadTimeout;
            while (result.Status is ImportStatus.NeedsReload or ImportStatus.NoGuideOnPage && DateTime.UtcNow < giveUp)
            {
                await Task.Delay(ReloadDelay);
                result = await ReadAsync(url);
            }

            if (result.IsSuccess)
            {
                Finish(result);
                return;
            }

            Hint.Text = result.Message;
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Builds] Could not read the page.");
            Hint.Text = "This page could not be read. Try again, or open another build.";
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
    private async Task<GuideImportResult> ReadAsync(string url)
    {
        await RunAsync($"window.__sidekickGuide = null; Promise.resolve().then(() => ({importer.PageScript})).then(x => window.__sidekickGuide = x ?? '', () => window.__sidekickGuide = ''); 0");
        var start = DateTime.UtcNow;
        while (DateTime.UtcNow - start < ReadTimeout)
        {
            await Task.Delay(150);
            if (await RunAsync("window.__sidekickGuide === null ? 'waiting' : 'ready'") != "ready")
            {
                continue;
            }

            var content = await RunAsync("window.__sidekickGuide");
            return await Task.Run(() => importer.ImportPage(url, content ?? string.Empty));
        }

        return new GuideImportResult(ImportStatus.Failed, null, "The page took too long. Wait until it is loaded, then try again.", url);
    }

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

    private void Finish(GuideImportResult result)
    {
        completion.TrySetResult(result);
        Close();
    }
}
