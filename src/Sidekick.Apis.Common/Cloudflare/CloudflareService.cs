using Microsoft.Extensions.Logging;
using Sidekick.Common.Dialogs;
using Sidekick.Common.Settings;

namespace Sidekick.Apis.Common.Cloudflare;

public class CloudflareService
(
    ISettingsService settingsService,
    BrowserDialogProvider browserDialogProvider,
    ILogger<CloudflareService> logger
) : ICloudflareService
{
    /// <summary>
    /// How long the site isn't asked again after a check that the player closed or that didn't work.
    /// </summary>
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(5);

    private Dictionary<string, Task<bool>> PendingChallenges { get; } = [];

    private DateTime LastTry { get; set; }

    public Task<bool> Challenge(string clientName, Uri? uri = null, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("[CloudflareService] Starting Cloudflare challenge.");

        if (uri == null)
        {
            logger.LogInformation("[CloudflareService] No uri provided, skipping.");
            return Task.FromResult(false);
        }

        lock (PendingChallenges)
        {
            // An answer is only good for the requests that waited for it. After a no, the window doesn't come back for a while.
            if (PendingChallenges.TryGetValue(clientName, out var challenge) && (!challenge.IsCompleted || (!IsSolved(challenge) && DateTime.UtcNow - LastTry < RetryInterval)))
            {
                return challenge;
            }

            LastTry = DateTime.UtcNow;
            return PendingChallenges[clientName] = OpenBrowser(clientName, uri, cancellationToken);
        }

        static bool IsSolved(Task<bool> challenge) => challenge is { IsCompletedSuccessfully: true, Result: true };
    }

    private bool ShouldComplete(BrowserDialogProvider.ShouldCompleteArgs args)
    {
        return args.Cookies.ContainsKey("cf_clearance");
    }

    private async Task<bool> OpenBrowser(string clientName, Uri uri, CancellationToken cancellationToken)
    {
        var result = await browserDialogProvider.OpenBrowserWindow(uri, ShouldComplete);
        if (!result.Success)
        {
            logger.LogInformation("[CloudflareService] Cloudflare challenge failed.");
            return false;
        }

        logger.LogInformation("[CloudflareService] Setting user agent to: " + result.UserAgent);
        await settingsService.SetAsync(SettingKeys.CloudflareUserAgent, result.UserAgent);

        await browserDialogProvider.SaveCookies(clientName, result, cancellationToken);

        logger.LogInformation("[CloudflareService] Cloudflare challenge completed.");
        return true;
    }

    public async Task InitializeHttpRequest(string clientName, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.UserAgent.Clear();

        var userAgent = await settingsService.GetStringAsync(SettingKeys.CloudflareUserAgent);
        request.Headers.UserAgent.ParseAdd(!string.IsNullOrEmpty(userAgent) ? userAgent : BrowserDialogProvider.DefaultUserAgent);

        var cookieString = await browserDialogProvider.GetCookieString(clientName, cancellationToken);
        if (!string.IsNullOrEmpty(cookieString))
        {
            logger.LogInformation("[CloudflareService] Adding cookie to request");
            // Append the cookie to the `Cookie` header
            if (!request.Headers.Contains("Cookie"))
            {
                request.Headers.Add("Cookie", cookieString);
            }
            else
            {
                request.Headers.Remove("Cookie");
                request.Headers.Add("Cookie", cookieString);
            }
        }
        else
        {
            logger.LogInformation("[CloudflareService] No cookies found");
        }
    }
}
