using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using Sidekick.Common.Platform.Linux.Wayland;

namespace Sidekick.Common.Platform.Linux;

/// <summary>
/// Opens URLs through <see cref="XdgOpen"/>, so the browser doesn't inherit the AppImage's bundled libraries.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
public class LinuxBrowserProvider(ILogger<LinuxBrowserProvider> logger) : IBrowserProvider
{
    /// <inheritdoc />
    public void OpenUri(Uri uri)
    {
        logger.LogInformation("[Browser] Opening: {uri}", uri.AbsoluteUri);

        try
        {
            XdgOpen.Start(uri.AbsoluteUri);
            _ = RaiseAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Browser] Failed to open URL: {uri}", uri.AbsoluteUri);
        }
    }

    private async Task RaiseAsync()
    {
        try
        {
            await KWinBrowserRaiser.RaiseAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[Browser] The link is open, but the browser could not be brought to the front.");
        }
    }
}
