using System.Net;
using Sidekick.Apis.Common.Limiter;
using Sidekick.Common.Exceptions;
using Xunit;

namespace Sidekick.Common.Tests.Limits;

public class LimitHandlerTests
{
    [Fact]
    public void SigningInReplacesTheLimitsFromBefore()
    {
        var handler = new LimitHandler(new TestClock());
        handler.HandleResponse(Create("search", ("Ip", "5:10:60,30:300:1800", "1:10:0,30:300:0")));
        handler.HandleResponse(Create("search", ("Account", "3:5:60", "1:5:0"), ("Ip", "8:10:60,60:300:1800", "1:10:0,31:300:0")));

        Assert.Equal([(3, 5), (8, 10), (60, 300)], handler.Rules.Select(x => (x.MaxHitCount, x.TimePeriod)));
        Assert.Equal(31, handler.Rules[2].Used);
    }

    [Fact]
    public void KeepsTheOldLimitsUntilTheNextAnswer()
    {
        var handler = new LimitHandler(new TestClock());
        handler.HandleResponse(Create("search", ("Ip", "30:300:1800", "28:300:0")));
        handler.ExpectChange();
        Assert.True(handler.MayHaveChanged);
        Assert.Equal(28, Assert.Single(handler.Rules).Used);

        handler.HandleResponse(new HttpResponseMessage(HttpStatusCode.Forbidden));
        Assert.True(handler.MayHaveChanged);

        handler.HandleResponse(Create("search", ("Ip", "60:300:1800", "29:300:0")));
        Assert.False(handler.MayHaveChanged);
        Assert.Equal(60, Assert.Single(handler.Rules).MaxHitCount);
    }

    [Fact]
    public void OtherPoliciesStay()
    {
        var handler = new LimitHandler(new TestClock());
        handler.HandleResponse(Create("search", ("Ip", "30:300:1800", "4:300:0")));
        handler.HandleResponse(Create("fetch", ("Ip", "12:4:10", "1:4:0")));

        Assert.Equal(["search", "fetch"], handler.Rules.Select(x => x.Policy));
    }

    [Fact]
    public void AnswersWithoutLimitsChangeNothing()
    {
        var handler = new LimitHandler(new TestClock());
        handler.HandleResponse(Create("search", ("Ip", "30:300:1800", "4:300:0")));
        handler.HandleResponse(new HttpResponseMessage(HttpStatusCode.Forbidden));

        Assert.Single(handler.Rules);
    }

    [Fact]
    public void TheCountGoesDownByItself()
    {
        var clock = new TestClock();
        var handler = new LimitHandler(clock);
        handler.HandleResponse(Create("search", ("Ip", "5:10:60,15:60:300", "4:10:0,4:60:0")));
        Assert.Equal([4, 4], handler.Rules.Select(x => x.Used));

        clock.Pass(TimeSpan.FromSeconds(10));
        Assert.Equal([0, 4], handler.Rules.Select(x => x.Used));

        clock.Pass(TimeSpan.FromSeconds(50));
        Assert.Equal([0, 0], handler.Rules.Select(x => x.Used));
    }

    [Fact]
    public async Task WaitsForTheOldestRequest()
    {
        var clock = new TestClock();
        var handler = new LimitHandler(clock);
        for (var i = 1; i <= 5; i++)
        {
            using (await handler.Lease(Search)) handler.HandleResponse(Create("search", ("Ip", "5:10:60", $"{i}:10:0")), Search);
            clock.Pass(TimeSpan.FromSeconds(1));
        }

        var start = clock.GetUtcNow();
        using (await handler.Lease(Search))
        {
        }

        // The first one was made 5 seconds ago.
        Assert.Equal(5, (clock.GetUtcNow() - start).TotalSeconds, 0);
        Assert.Equal(5, handler.Rules[0].Used);
    }

    [Fact]
    public async Task LoadingItemsDoesNotWaitForSearches()
    {
        var clock = new TestClock();
        var handler = new LimitHandler(clock);
        handler.HandleResponse(Create("fetch", ("Ip", "12:4:10", "1:4:0")), Fetch);
        handler.HandleResponse(Create("search", ("Ip", "30:300:1800", "30:300:0")), Search);

        var start = clock.GetUtcNow();
        using (await handler.Lease(Fetch))
        {
        }

        Assert.Equal(start, clock.GetUtcNow());
        Assert.Equal([2, 30], handler.Rules.Select(x => x.Used));
        await Assert.ThrowsAsync<SidekickException>(() => handler.Lease(Search));
    }

    [Fact]
    public async Task TakesTheBreakTheSiteWants()
    {
        var clock = new TestClock();
        var handler = new LimitHandler(clock);
        var refused = Create("search", ("Ip", "5:10:60", "6:10:60"));
        refused.StatusCode = HttpStatusCode.TooManyRequests;
        handler.HandleResponse(refused, Search);
        Assert.Equal(5, handler.Rules[0].Used);
        Assert.NotNull(handler.Rules[0].BlockedUntil);

        var start = clock.GetUtcNow();
        using (await handler.Lease(Search))
        {
        }

        Assert.Equal(60, (clock.GetUtcNow() - start).TotalSeconds, 0);
        Assert.Null(handler.Rules[0].BlockedUntil);
    }

    [Fact]
    public async Task ARequestThatGaveUpDoesNotCount()
    {
        var handler = new LimitHandler(new TestClock());
        handler.HandleResponse(Create("search", ("Ip", "5:10:60", "1:10:0")), Search);
        using var first = await handler.Lease(Search);
        using var cancellation = new CancellationTokenSource(50);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.Lease(Search, cancellation.Token));
        Assert.Equal(2, handler.Rules[0].Used);
    }

    [Fact]
    public void RequestsFromBeforeTheStartAreNotAllNew()
    {
        var handler = new LimitHandler(new TestClock());
        handler.HandleResponse(Create("search", ("Ip", "30:300:1800,600:21600:3600", "30:300:0,600:21600:0")));

        // Nobody knows how old they are. The short limit waits to be sure, and the long one doesn't wait for six hours.
        Assert.Equal(300, handler.Rules[0].GetWait().TotalSeconds, 0);
        Assert.InRange(handler.Rules[1].GetWait().TotalSeconds, 1, 60);

        // What came since then is new.
        handler.HandleResponse(Create("search", ("Ip", "30:300:1800,600:21600:3600", "30:300:0,610:21600:0")));
        Assert.Equal(610, handler.Rules[1].CurrentHitCount);
    }

    [Fact]
    public async Task GoesOnAfterARestart()
    {
        var clock = new TestClock();
        var before = new LimitHandler(clock);
        for (var i = 1; i <= 3; i++)
        {
            using (await before.Lease(Search)) before.HandleResponse(Create("search", ("Ip", "3:21600:3600", $"{i}:21600:0")), Search);
            clock.Pass(TimeSpan.FromHours(1));
        }

        var after = new LimitHandler(clock);
        after.Restore(before.Save());

        Assert.Equal(3, after.Rules[0].Used);
        Assert.Equal(3, after.Rules[0].GetWait().TotalHours, 1);
        var problem = await Assert.ThrowsAsync<SidekickException>(() => after.Lease(Search));
        Assert.Contains("3 requests in 6 hours", problem.Message);
        Assert.Contains("about 3 hours", problem.Message);

        // Another part of the site has its own limits, also when it wasn't asked yet since the start.
        after.HandleResponse(Create("fetch", ("Ip", "12:4:10", "1:4:0")), Fetch);
        using (await after.Lease(Fetch))
        {
        }
    }

    private static readonly Uri Search = new("https://www.pathofexile.com/api/trade2/search/poe2/Some%20League");

    private static readonly Uri Fetch = new("https://www.pathofexile.com/api/trade2/fetch/abc,def?query=x");

    private static HttpResponseMessage Create(string policy, params (string Name, string Limits, string State)[] rules)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK);
        response.Headers.Add("X-Rate-Limit-Policy", policy);
        response.Headers.Add("X-Rate-Limit-Rules", string.Join(',', rules.Select(x => x.Name)));
        foreach (var (name, limits, state) in rules)
        {
            response.Headers.Add($"X-Rate-Limit-{name}", limits);
            response.Headers.Add($"X-Rate-Limit-{name}-State", state);
        }

        return response;
    }
}
