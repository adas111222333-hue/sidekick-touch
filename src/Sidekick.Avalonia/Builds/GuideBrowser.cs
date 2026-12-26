using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Sidekick.Builds.Import;
using Sidekick.Modules.Builds;

namespace Sidekick.Avalonia.Builds;

/// <inheritdoc/>
public class GuideBrowser(IGuideImporter importer) : IGuideBrowser
{
    /// <inheritdoc/>
    public async Task<GuideImportResult?> BrowseAsync(string? url = null)
    {
        var completion = new TaskCompletionSource<GuideImportResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            foreach (var open in GetWindows().OfType<GuideBrowserWindow>().ToList())
            {
                open.Close();
            }

            new GuideBrowserWindow(new Uri(url ?? importer.BrowseUrl), completion).Show();
        });
        return await completion.Task;
    }

    private static IReadOnlyList<Window> GetWindows() => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Windows ?? [];
}
