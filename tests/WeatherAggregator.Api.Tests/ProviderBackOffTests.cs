using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WeatherAggregator.Models;
using WeatherAggregator.Services;

namespace WeatherAggregator.Api.Tests;

public class ProviderBackOffTests
{
    private const double Lat = 43.65;
    private const double Lon = -79.38;

    [Fact]
    public async Task EmptyResult_CountsAsFailure_AndCoolingLocationMakesNoUpstreamCall()
    {
        var handler = new ScriptedHandler { Respond = (_, _) => Task.FromResult(Json("{\"features\":[]}")) };
        var h = Build(handler);

        Assert.Null(await h.Ec.GetCurrentAsync(Lat, Lon));
        Assert.Equal(1, handler.Calls);

        await Assert.ThrowsAsync<SourceCoolingDownException>(() => h.Ec.GetCurrentAsync(Lat, Lon));
        Assert.Equal(1, handler.Calls); // no upstream call while cooling down (FR-004, SC-001)
    }

    [Fact]
    public async Task UnresponsiveSource_TimesOut_CountsAsFailure()
    {
        var handler = new ScriptedHandler
        {
            Respond = async (_, ct) =>
            {
                await Task.Delay(Timeout.Infinite, ct);
                return Json("{}");
            }
        };
        var h = Build(handler, timeoutSeconds: 1);

        var clock = Stopwatch.StartNew();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => h.Ec.GetCurrentAsync(Lat, Lon));
        clock.Stop();

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"Lookup took {clock.Elapsed}, expected about 1 s");
        await Assert.ThrowsAsync<SourceCoolingDownException>(() => h.Ec.GetCurrentAsync(Lat, Lon));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task CachedResult_IsServed_EvenWhileCoolingDown()
    {
        var handler = new ScriptedHandler(); // every call returns 500
        var h = Build(handler);
        var cached = new WeatherObservation(
            "weather.gc.ca", "Toronto", 5.0, null, null, null, null, DateTime.UtcNow, []);
        h.Cache.Set(FormattableString.Invariant($"ec-current-{Lat:F2}-{Lon:F2}"), cached);
        h.BackOff.RecordFailure("weather.gc.ca", Lat, Lon);

        var result = await h.Ec.GetCurrentAsync(Lat, Lon);

        Assert.Same(cached, result);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task NwsFailure_StartsCooldown_AndNextRequestIsSkipped()
    {
        var handler = new ScriptedHandler(); // points lookup returns 500
        var h = Build(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() => h.Nws.GetCurrentAsync(Lat, Lon));
        Assert.Equal(1, handler.Calls);

        await Assert.ThrowsAsync<SourceCoolingDownException>(() => h.Nws.GetCurrentAsync(Lat, Lon));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task ConcurrentRequests_ForFailingLocation_CauseAtMostThreeUpstreamCalls()
    {
        var handler = new ScriptedHandler { Respond = async (_, _) => { await Task.Delay(50); return new HttpResponseMessage(HttpStatusCode.InternalServerError); } };
        var h = Build(handler);

        var requests = Enumerable.Range(0, 100).Select(async _ =>
        {
            try { await h.Ec.GetCurrentAsync(Lat, Lon); }
            catch (SourceCoolingDownException) { }
        });
        await Task.WhenAll(requests);

        Assert.True(handler.Calls <= 3, $"Expected at most 3 upstream calls, got {handler.Calls}");
    }

    [Theory]
    [InlineData(true)]  // NWS throws on a 429
    [InlineData(false)] // EC Canada returns null on a 429
    public async Task ThrottledLookup_PausesTheSource_ForEveryLocation(bool nws)
    {
        var handler = new ScriptedHandler { Respond = (_, _) => Task.FromResult(Throttled(60)) };
        var h = Build(handler);
        Func<double, double, Task<WeatherObservation?>> get = nws ? h.Nws.GetCurrentAsync : h.Ec.GetCurrentAsync;

        var first = await Assert.ThrowsAsync<SourceCoolingDownException>(() => get(Lat, Lon));
        Assert.InRange(first.RemainingSeconds, 55, 60); // becomes Retry-After on the 503

        await Assert.ThrowsAsync<SourceCoolingDownException>(() => get(Lat + 1, Lon + 1));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task CachedResult_IsServed_WhileTheSourceIsPaused()
    {
        var handler = new ScriptedHandler();
        var h = Build(handler);
        var cached = new WeatherObservation(
            "weather.gc.ca", "Toronto", 5.0, null, null, null, null, DateTime.UtcNow, []);
        h.Cache.Set(FormattableString.Invariant($"ec-current-{Lat:F2}-{Lon:F2}"), cached);
        h.BackOff.RecordSourceThrottle("weather.gc.ca", null);

        Assert.Same(cached, await h.Ec.GetCurrentAsync(Lat, Lon));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task PauseOnOneSource_DoesNotBlockTheOther()
    {
        var handler = new ScriptedHandler();
        var h = Build(handler);
        h.BackOff.RecordSourceThrottle("weather.gc.ca", null);

        await Assert.ThrowsAsync<HttpRequestException>(() => h.Nws.GetCurrentAsync(Lat, Lon));

        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task AfterThePause_TheNextRequestReachesTheSource()
    {
        var time = new ManualTimeProvider();
        var handler = new ScriptedHandler { Respond = (_, _) => Task.FromResult(Throttled(60)) };
        var h = Build(handler, time: time);
        await Assert.ThrowsAsync<SourceCoolingDownException>(() => h.Ec.GetCurrentAsync(Lat, Lon));

        time.Advance(TimeSpan.FromSeconds(61));
        await Assert.ThrowsAsync<SourceCoolingDownException>(() => h.Ec.GetCurrentAsync(Lat, Lon));

        Assert.Equal(2, handler.Calls); // the throttled lookup left no location cooldown behind
    }

    private static HttpResponseMessage Throttled(int seconds)
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(seconds));
        return response;
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static Harness Build(ScriptedHandler handler, int timeoutSeconds = 10, TimeProvider? time = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddSingleton(time ?? TimeProvider.System);
        services.Configure<UpstreamBackOffOptions>(o => o.CallTimeoutSeconds = timeoutSeconds);
        services.AddSingleton<UpstreamBackOff>();
        services.AddHttpClient("NWS", c => c.BaseAddress = new Uri("https://api.weather.gov/"))
            .AddHttpMessageHandler(sp => new ThrottleSignalHandler(sp.GetRequiredService<UpstreamBackOff>(), "weather.gov"))
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddHttpClient("EcCanada", c => c.BaseAddress = new Uri("https://api.weather.gc.ca/"))
            .AddHttpMessageHandler(sp => new ThrottleSignalHandler(sp.GetRequiredService<UpstreamBackOff>(), "weather.gc.ca"))
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddSingleton<NwsProvider>();
        services.AddSingleton<EnvCanadaProvider>();

        var sp = services.BuildServiceProvider();
        return new Harness(
            sp.GetRequiredService<NwsProvider>(),
            sp.GetRequiredService<EnvCanadaProvider>(),
            sp.GetRequiredService<UpstreamBackOff>(),
            sp.GetRequiredService<IMemoryCache>());
    }

    private sealed record Harness(NwsProvider Nws, EnvCanadaProvider Ec, UpstreamBackOff BackOff, IMemoryCache Cache);

    /// <summary>Fake upstream: counts calls and returns a scripted response (500 by default).</summary>
    private sealed class ScriptedHandler : HttpMessageHandler
    {
        public int Calls;

        public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Respond { get; init; } =
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            return await Respond(request, cancellationToken);
        }
    }
}
