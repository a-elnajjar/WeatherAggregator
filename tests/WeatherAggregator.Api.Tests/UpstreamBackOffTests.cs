using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WeatherAggregator.Services;

namespace WeatherAggregator.Api.Tests;

public class UpstreamBackOffTests
{
    private static readonly TimeSpan Start = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Max = TimeSpan.FromSeconds(300);

    [Theory]
    [InlineData(1, 30)]
    [InlineData(2, 60)]
    [InlineData(3, 120)]
    [InlineData(4, 240)]
    [InlineData(5, 300)]
    [InlineData(9, 300)]
    public void ComputeCooldown_DoublesFromStartAndCapsAtMaximum(int consecutiveFailures, double expectedSeconds)
    {
        var cooldown = UpstreamBackOff.ComputeCooldown(consecutiveFailures, Start, Max);

        Assert.Equal(expectedSeconds, cooldown.TotalSeconds);
    }

    [Fact]
    public void RecordFailure_StartsCooldownOfConfiguredStart()
    {
        var backOff = Create();

        backOff.RecordFailure("weather.gov", 40.71, -74.01);

        var ex = Assert.Throws<SourceCoolingDownException>(
            () => backOff.ThrowIfCoolingDown("weather.gov", 40.71, -74.01));
        Assert.InRange(ex.RemainingSeconds, 29, 30);
    }

    [Fact]
    public void RecordFailure_ConsecutiveFailuresDoubleTheCooldown()
    {
        var backOff = Create();

        backOff.RecordFailure("weather.gov", 40.71, -74.01);
        backOff.RecordFailure("weather.gov", 40.71, -74.01);

        var ex = Assert.Throws<SourceCoolingDownException>(
            () => backOff.ThrowIfCoolingDown("weather.gov", 40.71, -74.01));
        Assert.InRange(ex.RemainingSeconds, 59, 60);
    }

    [Fact]
    public void RecordFailure_CooldownNeverExceedsConfiguredMaximum()
    {
        var backOff = Create();

        for (var i = 0; i < 8; i++)
            backOff.RecordFailure("weather.gov", 40.71, -74.01);

        var ex = Assert.Throws<SourceCoolingDownException>(
            () => backOff.ThrowIfCoolingDown("weather.gov", 40.71, -74.01));
        Assert.InRange(ex.RemainingSeconds, 299, 300);
    }

    [Fact]
    public void RecordSuccess_ClearsCooldownAndFailureHistory()
    {
        var backOff = Create();
        backOff.RecordFailure("weather.gov", 40.71, -74.01);
        backOff.RecordFailure("weather.gov", 40.71, -74.01);

        backOff.RecordSuccess("weather.gov", 40.71, -74.01);

        backOff.ThrowIfCoolingDown("weather.gov", 40.71, -74.01); // must not throw

        // History is cleared, so the next failure starts again at the first step.
        backOff.RecordFailure("weather.gov", 40.71, -74.01);
        var ex = Assert.Throws<SourceCoolingDownException>(
            () => backOff.ThrowIfCoolingDown("weather.gov", 40.71, -74.01));
        Assert.InRange(ex.RemainingSeconds, 29, 30);
    }

    [Fact]
    public void Cooldown_IsScopedToSourceAndLocation()
    {
        var backOff = Create();
        backOff.RecordFailure("weather.gov", 40.71, -74.01);

        backOff.ThrowIfCoolingDown("weather.gc.ca", 40.71, -74.01);
        backOff.ThrowIfCoolingDown("weather.gov", 43.65, -79.38);
    }

    [Fact]
    public void Key_RoundsCoordinatesToTwoDecimalPlaces()
    {
        var key = UpstreamBackOff.Key("weather.gov", 40.714, -74.006);

        Assert.Equal("weather.gov|40.71|-74.01", key);
    }

    private static UpstreamBackOff Create()
    {
        var options = Options.Create(new UpstreamBackOffOptions
        {
            CooldownStartSeconds = 30,
            CooldownMaxSeconds = 300
        });

        return new UpstreamBackOff(
            new MemoryCache(new MemoryCacheOptions()),
            options,
            NullLogger<UpstreamBackOff>.Instance,
            TimeProvider.System);
    }
}
