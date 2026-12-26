using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Sidekick.Modules.Builds;

namespace Sidekick.Avalonia.Builds;

/// <inheritdoc/>
public class GuideBrowser : IGuideBrowser
{
    /// <inheritdoc/>
    public async Task<BrowsedPage?> BrowseAsync(string url, bool readAtOnce = false)
    {
        var completion = new TaskCompletionSource<BrowsedPage?>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            foreach (var open in GetWindows().OfType<GuideBrowserWindow>().ToList())
            {
                open.Close();
            }

            new GuideBrowserWindow(new Uri(url), readAtOnce, completion).Show();
        });
        return await completion.Task;
    }

    private static IReadOnlyList<Window> GetWindows() => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Windows ?? [];
}
