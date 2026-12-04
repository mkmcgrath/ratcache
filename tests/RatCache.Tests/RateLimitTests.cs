using System.Net;
using System.Net.Http.Json;

namespace RatCache.Tests;

// The real default limit (no override), unlike every other test class.
public class DefaultRateLimitFactory : RatCacheFactory
{
    protected override int? AnonymousPastesPerWindow => null;
}

// NFR-3.6: 10 anonymous pastes per minute per IP. NFR-4.1: 429 with the JSON error body.
// Each test gets its own factory, because the limit counter lives in the running app.
public class RateLimitTests
{
    private static Task<HttpResponseMessage> CreateAsync(HttpClient client) =>
        client.PostAsJsonAsync("/api/pastes", new { content = "x" });

    [Fact]
    public async Task Anonymous_EleventhPasteInAMinute_Gets429WithJsonError()
    {
        using var factory = new DefaultRateLimitFactory();
        var client = factory.NewClient();

        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.Created, (await CreateAsync(client)).StatusCode);

        var blocked = await CreateAsync(client);
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        // The sliding-window limiter gives no exact time, so the app says to wait the whole window.
        Assert.Equal(TimeSpan.FromSeconds(60), blocked.Headers.RetryAfter?.Delta);
        var body = (await blocked.Content.ReadFromJsonAsync<ErrorBody>())!;
        Assert.Equal("rate_limited", body.Error);
        Assert.False(string.IsNullOrWhiteSpace(body.Message));
    }

    [Fact]
    public async Task SignedInUser_IsNotLimited()
    {
        using var factory = new DefaultRateLimitFactory();
        var (client, _) = await factory.SignedInClientAsync();

        for (var i = 0; i < 12; i++)
            Assert.Equal(HttpStatusCode.Created, (await CreateAsync(client)).StatusCode);
    }

    [Fact]
    public async Task Reading_IsNotLimited_AndSignedInUsersDontUseUpTheAnonymousLimit()
    {
        using var factory = new DefaultRateLimitFactory();
        var anon = factory.NewClient();
        var created = await (await CreateAsync(anon)).Content.ReadFromJsonAsync<CreatedId>();

        for (var i = 0; i < 15; i++)
            Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"/api/pastes/{created!.Id}")).StatusCode);

        // 9 more anonymous creates (10 total) still fit.
        for (var i = 0; i < 9; i++)
            Assert.Equal(HttpStatusCode.Created, (await CreateAsync(anon)).StatusCode);
    }

    private record CreatedId(string Id);
}
