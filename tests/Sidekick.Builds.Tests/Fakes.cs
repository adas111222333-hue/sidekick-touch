using Microsoft.Extensions.Logging.Abstractions;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Data;
using Sidekick.Builds.Import;

namespace Sidekick.Builds.Tests;

/// <summary>
/// The parts of the library as the app puts them together, without a network.
/// </summary>
internal static class Fakes
{
    public static BuildGameData GameData { get; } = new();

    public static CampaignData Campaign { get; } = new();

    /// <summary>Makes an importer. Every page answers as given, or like a site that wants a browser.</summary>
    public static GuideImporter CreateImporter(Func<string, HttpResponseMessage>? respond = null) => new(
        new WebLoader(new FakeClientFactory(respond ?? (_ => new HttpResponseMessage(System.Net.HttpStatusCode.Forbidden))), NullLogger<WebLoader>.Instance),
        new MobalyticsParser(GameData, new RewardMatcher(Campaign), NullLogger<MobalyticsParser>.Instance),
        new MobalyticsCharacterParser(GameData),
        new BuildFileParser(GameData),
        new PobParser(GameData, Campaign, new RewardMatcher(Campaign)),
        new GuideFinisher(GameData, Campaign),
        new BuildsOptions
        {
            DataFolder = Path.Combine(Path.GetTempPath(), "sidekick-builds-tests"),
        },
        NullLogger<GuideImporter>.Instance);

    private sealed class FakeClientFactory(Func<string, HttpResponseMessage> respond) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new FakeHandler(respond));
    }

    private sealed class FakeHandler(Func<string, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(respond(request.RequestUri!.ToString()));
    }
}
