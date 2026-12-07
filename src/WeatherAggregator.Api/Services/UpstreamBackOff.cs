using System.Net.Http.Headers;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace WeatherAggregator.Services;

/// <summary>
/// Back-off for upstream weather sources, held in <see cref="IMemoryCache"/>.
/// <list type="bullet">
/// <item>Per-location failure cooldown (feature 001, research.md D3–D5, D10). Records expire after the
/// cooldown maximum, so memory stays bounded. A successful lookup removes the record.</item>
/// <item>Whole-source pause after a throttling answer (feature 002, research.md T3–T5, T8).</item>
/// </list>
/// </summary>
public sealed class UpstreamBackOff
{
    private readonly IMemoryCache cache;
    private readonly UpstreamBackOffOptions options;
    private readonly ILogger<UpstreamBackOff> logger;
    private readonly TimeProvider time;
    private readonly object pauseLock = new();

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
    /// Throws <see cref="SourceCoolingDownException"/> if the whole source is paused, or the location
    /// is still cooling down for this source. Does not contact the source.
    /// </summary>
    public void ThrowIfCoolingDown(string source, double lat, double lon)
    {
        ThrowIfSourcePaused(source); // checked first, so Retry-After reports the source's wait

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

    /// <summary>
    /// Records a failed lookup. While the source is paused, the failure is the pause: the location gets
    /// no cooldown of its own, and the caller receives the pause wait for Retry-After (research.md T8).
    /// </summary>
    public void RecordLookupFailure(string source, double lat, double lon)
    {
        if (RemainingSourcePause(source) is { } remaining)
            throw new SourceCoolingDownException(remaining.TotalSeconds);

        RecordFailure(source, lat, lon);
    }

    /// <summary>Throws if the whole source is paused. Does not contact the source.</summary>
    public void ThrowIfSourcePaused(string source)
    {
        if (RemainingSourcePause(source) is not { } remaining)
            return;

        logger.LogInformation("Skipping {Source} call: source paused for {Seconds:F0} more seconds",
            source, remaining.TotalSeconds);
        throw new SourceCoolingDownException(remaining.TotalSeconds);
    }

    /// <summary>Time left in the source pause, or null when the source is not paused.</summary>
    public TimeSpan? RemainingSourcePause(string source)
    {
        lock (pauseLock)
        {
            if (!cache.TryGetValue(PauseKey(source), out PauseRecord? record) || record is null)
                return null;

            var remaining = record.PausedUntil - time.GetUtcNow();
            if (remaining > TimeSpan.Zero)
                return remaining;

            if (!record.EndLogged)
            {
                record.EndLogged = true;
                logger.LogInformation("Source pause ended for {Source}", source);
            }
            return null;
        }
    }

    /// <summary>
    /// Pauses the whole source after a throttling answer. A usable stated wait is applied, capped at the
    /// cooldown maximum. Otherwise the cooldown schedule applies, doubling with each consecutive pause.
    /// Answers that arrive during a pause (calls already in flight) belong to that pause: they neither
    /// raise the count nor shorten the wait.
    /// </summary>
    public void RecordSourceThrottle(string source, RetryConditionHeaderValue? retryAfter)
    {
        lock (pauseLock)
        {
            var key = PauseKey(source);
            var previous = cache.TryGetValue(key, out PauseRecord? existing) ? existing : null;
            var now = time.GetUtcNow();
            var active = previous is not null && previous.PausedUntil > now;
            var count = (previous?.ConsecutiveThrottles ?? 0) + (active ? 0 : 1);
            var max = TimeSpan.FromSeconds(options.CooldownMaxSeconds);

            var stated = StatedWait(retryAfter);
            var pause = stated is { } wait
                ? TimeSpan.FromTicks(Math.Min(wait.Ticks, max.Ticks))
                : ComputeCooldown(count, TimeSpan.FromSeconds(options.CooldownStartSeconds), max);

            var until = now + pause;
            if (active && previous!.PausedUntil >= until)
                return;

            // No expiration: the count must survive until the next success. Only two sources exist.
            cache.Set(key, new PauseRecord { ConsecutiveThrottles = count, PausedUntil = until });

            logger.LogWarning(
                "{Source} asked to slow down; pausing all calls for {Seconds:F0} seconds ({Reason}, consecutive throttles {Count})",
                source, pause.TotalSeconds, stated is null ? "default wait" : "stated wait", count);
        }
    }

    /// <summary>
    /// Resets the throttle count after a successful response. An active pause stays: a call that was
    /// already in flight must not cancel the wait the source asked for.
    /// </summary>
    public void RecordSourceSuccess(string source)
    {
        lock (pauseLock)
        {
            var key = PauseKey(source);
            if (!cache.TryGetValue(key, out PauseRecord? record) || record is null
                || record.PausedUntil > time.GetUtcNow())
                return;

            cache.Remove(key);
            logger.LogInformation("Throttle count cleared for {Source}", source);
        }
    }

    // Retry-After as delta-seconds or HTTP-date. Null when missing, invalid, zero, or in the past (research.md T3).
    private TimeSpan? StatedWait(RetryConditionHeaderValue? retryAfter)
    {
        if (retryAfter is null)
            return null;

        var wait = retryAfter.Delta
                   ?? (retryAfter.Date is { } date ? date - time.GetUtcNow() : (TimeSpan?)null);
        return wait > TimeSpan.Zero ? wait : null;
    }

    private static string PauseKey(string source) => $"pause|{source}";

    private sealed record FailureRecord(int ConsecutiveFailures, DateTimeOffset NextAllowedAt);

    private sealed class PauseRecord
    {
        public required int ConsecutiveThrottles { get; init; }
        public required DateTimeOffset PausedUntil { get; init; }
        public bool EndLogged { get; set; }
    }
}
