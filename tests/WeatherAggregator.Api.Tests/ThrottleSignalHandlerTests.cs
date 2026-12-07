using System.Net;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WeatherAggregator.Services;

namespace WeatherAggregator.Api.Tests;

public class ThrottleSignalHandlerTests
{
    private const string Source = "weather.gov";

    private readonly UpstreamBackOff backOff = TestBackOff.Create(new MemoryCache(new MemoryCacheOptions()));

    [Theory]
    [InlineData(429, "60", 60)]
    [InlineData(429, null, 30)]
    [InlineData(503, "60", 60)]
    [InlineData(503, "soon", 30)] // unreadable value: default wait
    public async Task ThrottlingAnswer_PausesTheSource(int status, string? retryAfter, int expectedSeconds)
    {
        using var client = Client(new Upstream(status, retryAfter));

        await Send(client);

        var remaining = backOff.RemainingSourcePause(Source);
        Assert.NotNull(remaining);
        Assert.InRange(remaining.Value.TotalSeconds, expectedSeconds - 5, expectedSeconds);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(503)] // an outage, not a request to slow down
    [InlineData(404)]
    public async Task OtherErrors_DoNotPauseTheSource(int status)
    {
        using var client = Client(new Upstream(status, retryAfter: null));

        await Send(client);

        Assert.Null(backOff.RemainingSourcePause(Source));
    }

    [Fact]
    public async Task PausedSource_IsNotContacted()
    {
        var upstream = new Upstream(429, "60");
        using var client = Client(upstream);
        await Send(client);

        await Assert.ThrowsAsync<SourceCoolingDownException>(() => Send(client));

        Assert.Equal(1, upstream.Calls);
    }

    [Fact]
    public async Task SuccessfulAnswer_ResetsTheThrottleCount()
    {
        var time = new ManualTimeProvider();
        var timed = new UpstreamBackOff(new MemoryCache(new MemoryCacheOptions()),
            Options.Create(new UpstreamBackOffOptions()), NullLogger<UpstreamBackOff>.Instance, time);
        timed.RecordSourceThrottle(Source, null);
        time.Advance(TimeSpan.FromSeconds(30));
        using var client = new HttpMessageInvoker(
            new ThrottleSignalHandler(timed, Source) { InnerHandler = new Upstream(200, retryAfter: null) });

        await Send(client);
        timed.RecordSourceThrottle(Source, null);

        Assert.Equal(30, timed.RemainingSourcePause(Source)!.Value.TotalSeconds); // 60 if not reset
    }

    private HttpMessageInvoker Client(Upstream upstream) =>
        new(new ThrottleSignalHandler(backOff, Source) { InnerHandler = upstream });

    private static Task<HttpResponseMessage> Send(HttpMessageInvoker client) =>
        client.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://api.weather.gov/"), CancellationToken.None);

    private sealed class Upstream(int status, string? retryAfter) : HttpMessageHandler
    {
        public int Calls;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            var response = new HttpResponseMessage((HttpStatusCode)status);
            if (retryAfter is not null)
                response.Headers.TryAddWithoutValidation("Retry-After", retryAfter);
            return Task.FromResult(response);
        }
    }
}
