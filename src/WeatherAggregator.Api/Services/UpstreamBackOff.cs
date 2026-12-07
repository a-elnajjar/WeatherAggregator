using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace WeatherAggregator.Services;

/// <summary>
/// Per-location failure cooldown for upstream weather sources (research.md D3–D5, D10).
/// Failure records live in <see cref="IMemoryCache"/> and expire after the cooldown maximum,
/// so memory stays bounded. A successful lookup removes the record.
/// </summary>
public sealed class UpstreamBackOff
{
    private readonly IMemoryCache cache;
    private readonly UpstreamBackOffOptions options;
    private readonly ILogger<UpstreamBackOff> logger;
    private readonly TimeProvider time;

    public UpstreamBackOff(
        IMemoryCache cache,
        IOptions<UpstreamBackOffOptions> options,
        ILogger<UpstreamBackOff> logger,
        TimeProvider time)
    {
        this.cache = cache;
        this.options = options.Value;
        this.logger = logger;
        this.time = time;
    }

    /// <summary>Time limit for one upstream lookup.</summary>
    public TimeSpan CallTimeout => TimeSpan.FromSeconds(options.CallTimeoutSeconds);

    /// <summary>
    /// Throws <see cref="SourceCoolingDownException"/> if the location is still cooling down
    /// for this source. Does not contact the source.
    /// </summary>
    public void ThrowIfCoolingDown(string source, double lat, double lon)
    {
        if (!cache.TryGetValue(Key(source, lat, lon), out FailureRecord? record) || record is null)
            return;

        var remaining = record.NextAllowedAt - time.GetUtcNow();
        if (remaining <= TimeSpan.Zero)
            return;

        logger.LogInformation(
            "Skipping {Source} lookup for ({Lat}, {Lon}): cooling down for {Seconds:F0} more seconds",
            source, lat, lon, remaining.TotalSeconds);
        throw new SourceCoolingDownException(remaining.TotalSeconds);
    }

    /// <summary>Records a failed lookup and starts or extends the cooldown.</summary>
    public void RecordFailure(string source, double lat, double lon)
    {
        var key = Key(source, lat, lon);
        var previous = cache.TryGetValue(key, out FailureRecord? existing) ? existing : null;
        var failures = (previous?.ConsecutiveFailures ?? 0) + 1;

        var cooldown = ComputeCooldown(failures,
            TimeSpan.FromSeconds(options.CooldownStartSeconds),
            TimeSpan.FromSeconds(options.CooldownMaxSeconds));

        cache.Set(
            key,
            new FailureRecord(failures, time.GetUtcNow() + cooldown),
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(options.CooldownMaxSeconds)
            });

        logger.LogWarning(
            "{Source} lookup failed for ({Lat}, {Lon}); consecutive failures {Failures}, cooldown {Seconds:F0} seconds",
            source, lat, lon, failures, cooldown.TotalSeconds);
    }

    /// <summary>Clears the failure history and cooldown after a successful lookup.</summary>
    public void RecordSuccess(string source, double lat, double lon)
    {
        var key = Key(source, lat, lon);
        if (!cache.TryGetValue(key, out _))
            return;

        cache.Remove(key);
        logger.LogInformation("Cooldown cleared for {Source} at ({Lat}, {Lon})", source, lat, lon);
    }

    /// <summary>
    /// Cooldown after <paramref name="consecutiveFailures"/> failures in a row:
    /// start × 2^(n−1), capped at <paramref name="max"/> (data-model.md cooldown table).
    /// </summary>
    public static TimeSpan ComputeCooldown(int consecutiveFailures, TimeSpan start, TimeSpan max)
    {
        var exponent = Math.Min(Math.Max(consecutiveFailures, 1) - 1, 30);
        var seconds = start.TotalSeconds * Math.Pow(2, exponent);
        return TimeSpan.FromSeconds(Math.Min(seconds, max.TotalSeconds));
    }

    /// <summary>Failure record key: <c>{source}|{lat:F2}|{lon:F2}</c> (data-model.md "Failure record.Key").</summary>
    public static string Key(string source, double lat, double lon) =>
        FormattableString.Invariant($"{source}|{lat:F2}|{lon:F2}");

    private sealed record FailureRecord(int ConsecutiveFailures, DateTimeOffset NextAllowedAt);
}
