using System.Net;

namespace WeatherAggregator.Services;

/// <summary>
/// Watches every response from one upstream source for throttling: HTTP 429, or HTTP 503 with
/// Retry-After (feature 002, research.md T1, T2, T7).
/// </summary>
public sealed class ThrottleSignalHandler(UpstreamBackOff backOff, string source) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // A lookup can make several calls; once the source is paused, the rest are not sent.
        backOff.ThrowIfSourcePaused(source);

        var response = await base.SendAsync(request, cancellationToken);

        if (IsThrottle(response))
            backOff.RecordSourceThrottle(source, response.Headers.RetryAfter);
        else if (response.IsSuccessStatusCode)
            backOff.RecordSourceSuccess(source);

        return response;
    }

    // Header presence, not the parsed value: a 503 with an unreadable Retry-After still asks us to wait.
    private static bool IsThrottle(HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.TooManyRequests
        || (response.StatusCode == HttpStatusCode.ServiceUnavailable && response.Headers.Contains("Retry-After"));
}
