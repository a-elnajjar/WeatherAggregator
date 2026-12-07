using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WeatherAggregator.Services;

namespace WeatherAggregator.Api.Tests;

/// <summary>Builds an <see cref="UpstreamBackOff"/> with default limits for provider tests.</summary>
internal static class TestBackOff
{
    public static UpstreamBackOff Create(IMemoryCache cache) =>
        new(cache, Options.Create(new UpstreamBackOffOptions()), NullLogger<UpstreamBackOff>.Instance, TimeProvider.System);
}
