using System.Net.Http.Headers;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WeatherAggregator.Services;

namespace WeatherAggregator.Api.Tests;

public class SourcePauseTests
{
    private const string Nws = "weather.gov";
    private const string Ec = "weather.gc.ca";

    private readonly ManualTimeProvider time = new();

    [Theory]
    [InlineData(60, 60)]   // stated wait used as given
    [InlineData(600, 300)] // capped at the maximum
    public void StatedWait_IsApplied_UpToTheMaximum(int statedSeconds, int expectedSeconds)
    {
        var backOff = Create();

        backOff.RecordSourceThrottle(Nws, Seconds(statedSeconds));

        Assert.Equal(expectedSeconds, Remaining(backOff, Nws));
    }

    [Fact]
    public void HttpDateWait_IsApplied()
    {
        var backOff = Create();

        backOff.RecordSourceThrottle(Nws, new RetryConditionHeaderValue(time.GetUtcNow().AddSeconds(90)));

        Assert.Equal(90, Remaining(backOff, Nws));
    }

    [Fact]
    public void NoUsableWait_DoublesWithEachConsecutiveThrottle_UpToTheMaximum()
    {
        var backOff = Create();
        RetryConditionHeaderValue?[] unusable =
            [null, Seconds(0), new RetryConditionHeaderValue(time.GetUtcNow().AddSeconds(-5)), null, null, null];

        var pauses = unusable.Select(retryAfter =>
        {
            backOff.RecordSourceThrottle(Nws, retryAfter);
            var pause = Remaining(backOff, Nws);
            time.Advance(TimeSpan.FromSeconds(pause!.Value));
            return pause;
        }).ToArray();

        Assert.Equal([30, 60, 120, 240, 300, 300], pauses);
    }

    [Fact]
    public void SuccessAfterThePause_ResetsTheCount()
    {
        var backOff = Create();
        backOff.RecordSourceThrottle(Nws, null);
        time.Advance(TimeSpan.FromSeconds(30));

        backOff.RecordSourceSuccess(Nws);

        backOff.RecordSourceThrottle(Nws, null);
        Assert.Equal(30, Remaining(backOff, Nws));
    }

    [Fact]
    public void SuccessDuringThePause_DoesNotCancelIt()
    {
        var backOff = Create();
        backOff.RecordSourceThrottle(Nws, Seconds(60));

        backOff.RecordSourceSuccess(Nws); // a call that was already in flight

        Assert.Equal(60, Remaining(backOff, Nws));
    }

    [Fact]
    public void AnswersDuringThePause_DoNotRaiseTheCountOrShortenTheWait()
    {
        var backOff = Create();
        backOff.RecordSourceThrottle(Nws, Seconds(120));

        for (var i = 0; i < 4; i++)
            backOff.RecordSourceThrottle(Nws, null);

        Assert.Equal(120, Remaining(backOff, Nws));
        time.Advance(TimeSpan.FromSeconds(120));
        backOff.RecordSourceThrottle(Nws, null);
        Assert.Equal(60, Remaining(backOff, Nws)); // second pause, not the sixth
    }

    [Fact]
    public void Pause_EndsAfterTheWait()
    {
        var backOff = Create();
        backOff.RecordSourceThrottle(Nws, Seconds(60));

        time.Advance(TimeSpan.FromSeconds(59));
        Assert.Throws<SourceCoolingDownException>(() => backOff.ThrowIfSourcePaused(Nws));

        time.Advance(TimeSpan.FromSeconds(1));
        backOff.ThrowIfSourcePaused(Nws);
        Assert.Null(backOff.RemainingSourcePause(Nws));
    }

    [Fact]
    public void Pause_CoversEveryLocationOfThatSourceOnly()
    {
        var backOff = Create();
        backOff.RecordSourceThrottle(Nws, Seconds(60));

        Assert.Throws<SourceCoolingDownException>(() => backOff.ThrowIfCoolingDown(Nws, 40.71, -74.01));
        Assert.Throws<SourceCoolingDownException>(() => backOff.ThrowIfCoolingDown(Nws, 34.05, -118.24));
        backOff.ThrowIfCoolingDown(Ec, 43.65, -79.38);
    }

    private static RetryConditionHeaderValue Seconds(int seconds) => new(TimeSpan.FromSeconds(seconds));

    private static double? Remaining(UpstreamBackOff backOff, string source) =>
        backOff.RemainingSourcePause(source)?.TotalSeconds;

    private UpstreamBackOff Create() =>
        new(new MemoryCache(new MemoryCacheOptions()), Options.Create(new UpstreamBackOffOptions()),
            NullLogger<UpstreamBackOff>.Instance, time);
}
