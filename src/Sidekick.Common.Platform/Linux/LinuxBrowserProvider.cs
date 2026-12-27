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

        _ = Task.Run(() => OpenAsync(uri.AbsoluteUri));
    }

    private async Task OpenAsync(string address)
    {
        // At the same time, because a browser that has to start can keep the opening program busy for as long as it runs.
        _ = RaiseAsync();
        try
        {
            // A browser that isn't running yet starts as a part of the desktop then, and not as a part of Sidekick with everything that is only for Sidekick.
            var (isOpen, message) = await XdgOpen.TryStartInSessionAsync(address);
            if (!isOpen)
            {
                logger.LogWarning("[Browser] The desktop session could not open it, trying it directly. {Message}", message);
                (isOpen, message) = await XdgOpen.TryStartAsync(address);
            }

            if (isOpen) logger.LogInformation("[Browser] The desktop took the link.{Message}", message.Length > 0 ? $" It said: {message}" : "");
            else logger.LogError("[Browser] The link could not be opened. {Message}", message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Browser] Failed to open URL: {uri}", address);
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
