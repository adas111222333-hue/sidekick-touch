using System.Net;
using Microsoft.Extensions.Logging;

namespace Sidekick.Builds.Import;

/// <summary>
/// Loads one page with a plain request that says who asks. When a site refuses that, it is not tried in another way: the player can open the page
/// in the in-app browser instead.
/// </summary>
internal sealed class WebLoader(IHttpClientFactory clientFactory, ILogger<WebLoader> logger)
{
    /// <summary>The name of the HTTP client.</summary>
    public const string ClientName = "Sidekick.Builds";

    /// <summary>Loads a page.</summary>
    /// <param name="url">The address.</param>
    /// <param name="cancellationToken">Cancels loading.</param>
    /// <returns>The content, or why there is none.</returns>
    public async Task<(string? Content, ImportStatus Status)> LoadAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var client = clientFactory.CreateClient(ClientName);
            using var response = await client.GetAsync(url, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            if (IsCheckForHumans(content)) return (null, ImportStatus.NeedsBrowser);
            if (response.IsSuccessStatusCode) return (content, ImportStatus.Success);

            logger.LogInformation("[Builds] {Host} answered with {Status}.", new Uri(url).Host, (int)response.StatusCode);
            return (null, response.StatusCode switch
            {
                HttpStatusCode.NotFound or HttpStatusCode.Gone => ImportStatus.NotFound,
                HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized or HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable or HttpStatusCode.MethodNotAllowed => ImportStatus.NeedsBrowser,
                _ => ImportStatus.Offline,
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or InvalidOperationException)
        {
            logger.LogInformation(e, "[Builds] {Url} could not be loaded.", url);
            return (null, ImportStatus.Offline);
        }
    }

    /// <summary>Pages that check for humans answer instead of the real page, some of them even with "200 OK".</summary>
    private static bool IsCheckForHumans(string content) => content.Length < 60_000 && (content.Contains("challenge-platform", StringComparison.Ordinal)
                                                                                           || content.Contains("cf-chl", StringComparison.Ordinal)
                                                                                           || content.Contains("<title>Just a moment", StringComparison.OrdinalIgnoreCase)
                                                                                           || content.Contains("captcha", StringComparison.OrdinalIgnoreCase));
}
