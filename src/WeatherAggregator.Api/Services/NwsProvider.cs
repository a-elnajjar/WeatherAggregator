using Microsoft.Extensions.Caching.Memory;
using WeatherAggregator.DTOs.External;
using WeatherAggregator.Models;

namespace WeatherAggregator.Services;

public class NwsProvider : INwsProvider
{
    private const string Source = "weather.gov";

    private readonly IHttpClientFactory factory;
    private readonly IMemoryCache cache;
    private readonly UpstreamBackOff backOff;
    private readonly ILogger<NwsProvider> logger;
    private readonly SemaphoreSlim fetchLock = new(1, 1);

    public NwsProvider(IHttpClientFactory factory, IMemoryCache cache, UpstreamBackOff backOff, ILogger<NwsProvider> logger)
    {
        this.factory = factory;
        this.cache = cache;
        this.backOff = backOff;
        this.logger = logger;
    }

    public async Task<WeatherObservation?> GetCurrentAsync(double lat, double lon)
    {
        var cacheKey = $"nws-{lat:F2}-{lon:F2}";
        if (cache.TryGetValue(cacheKey, out WeatherObservation? cached))
        {
            logger.LogInformation("NWS cache hit for ({Lat}, {Lon})", lat, lon);
            return cached;
        }

        // Fast path: a cooling-down location answers without waiting on the lock (SC-002).
        backOff.ThrowIfCoolingDown(Source, lat, lon);

        await fetchLock.WaitAsync();
        try
        {
            if (cache.TryGetValue(cacheKey, out cached))
            {
                logger.LogInformation("NWS cache hit for ({Lat}, {Lon})", lat, lon);
                return cached;
            }

            // Requests that waited on the lock re-check the cooldown set by the leader.
            backOff.ThrowIfCoolingDown(Source, lat, lon);

            WeatherObservation? obs;
            try
            {
                obs = await FetchCurrentAsync(lat, lon);
            }
            catch
            {
                backOff.RecordLookupFailure(Source, lat, lon);
                throw;
            }

            if (obs is null)
            {
                backOff.RecordLookupFailure(Source, lat, lon);
                return null;
            }

            backOff.RecordSuccess(Source, lat, lon);
            cache.Set(cacheKey, obs, TimeSpan.FromMinutes(10));
            return obs;
        }
        finally
        {
            fetchLock.Release();
        }
    }

    // NWS bundles current + forecast in the same API calls; reuse the cached result.
    public Task<WeatherObservation?> GetForecastAsync(double lat, double lon) =>
        GetCurrentAsync(lat, lon);

    // One lookup, limited to the whole back-off call budget (research.md D2).
    private async Task<WeatherObservation?> FetchCurrentAsync(double lat, double lon)
    {
        using var budget = new CancellationTokenSource(backOff.CallTimeout);
        var ct = budget.Token;

        var client = factory.CreateClient("NWS");

        var point = await client.GetFromJsonAsync<NwsPointResponse>($"points/{lat:F4},{lon:F4}", ct);
        if (point is null)
        {
            logger.LogWarning("NWS points response was null for ({Lat}, {Lon})", lat, lon);
            return null;
        }
        var forecastUrl = point.Properties.ForecastHourly;

        // Like EC Canada: one bulk request for the area, then pick the best station in memory.
        // Fall back to querying stations one by one if the zone has no usable data.
        var best = await GetBestFromZoneAsync(client, point.Properties.ForecastZone, lat, lon, ct)
                   ?? await GetBestFromStationListAsync(client, point.Properties.ObservationStations, ct);

        if (best is null)
        {
            logger.LogWarning("No NWS observations found for ({Lat}, {Lon})", lat, lon);
            return null;
        }

        var (stationId, obsProps) = best.Value;

        var forecast = await client.GetFromJsonAsync<NwsForecastResponse>(forecastUrl, ct);
        var periods = forecast!.Properties.Periods
            .Take(6)
            .Select((p, i) => new ForecastPeriod(
                Name:          string.IsNullOrEmpty(p.Name) ? GetDayName(i) : p.Name,
                Temperature:   TemperatureConverter.ToCelsius(p.Temperature, p.TemperatureUnit),
                WindSpeed:     WindSpeedConverter.ParseForecastText(p.WindSpeed),
                WindDirection: WindSpeedConverter.CompassToDegrees(p.WindDirection),
                Description:   p.ShortForecast
            ))
            .ToList();

        var obs = new WeatherObservation(
            Source:        Source,
            Location:      stationId,
            Temperature:   TemperatureConverter.ToCelsius(obsProps.Temperature?.Value, obsProps.Temperature?.UnitCode),
            WindSpeed:     WindSpeedConverter.ToKmh(obsProps.WindSpeed?.Value, obsProps.WindSpeed?.UnitCode),
            WindDirection: WindSpeedConverter.DirectionOrNullIfCalm(obsProps.WindSpeed?.Value, obsProps.WindDirection?.Value),
            Humidity:      obsProps.RelativeHumidity?.Value,
            Description:   obsProps.TextDescription,
            ObservedAt:    obsProps.Timestamp?.UtcDateTime ?? DateTime.UtcNow,
            Forecasts:     periods
        );

        logger.LogInformation("NWS data fetched for station {StationId}", stationId);
        return obs;
    }

    // Observations older than this (relative to the newest one in the zone) are ignored.
    // 75 min always covers one hourly METAR (issued ~:51) while keeping data fresh.
    private static readonly TimeSpan MaxObservationAge = TimeSpan.FromMinutes(75);

    // Hourly METAR reports carry the raw message; 5-minute automated readings do not.
    private static bool IsHourlyReport(NwsObservationProperties p) => !string.IsNullOrWhiteSpace(p.RawMessage);

    // Single call: GET {forecastZone}/observations returns recent reports from every station in the zone, newest first.
    private async Task<(string StationId, NwsObservationProperties Props)?> GetBestFromZoneAsync(
        HttpClient client, string? zoneUrl, double lat, double lon, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(zoneUrl))
            return null;

        try
        {
            var zone = await client.GetFromJsonAsync<NwsObservationCollection>($"{zoneUrl.TrimEnd('/')}/observations?limit=100", ct);
            var features = zone?.Features
                .Where(f => !string.IsNullOrWhiteSpace(f.Properties.StationId) && f.Properties.Timestamp is not null)
                .ToList();

            if (features is null || features.Count == 0)
            {
                logger.LogInformation("NWS zone {Zone} returned no observations", zoneUrl);
                return null;
            }

            var cutoff = features.Max(f => f.Properties.Timestamp!.Value) - MaxObservationAge;

            // Per station: most complete report first; on a tie prefer the hourly METAR (has rawMessage)
            // over 5-minute automated readings, which can report momentary calm; then newest.
            // Then rank stations by completeness first and distance second.
            var best = features
                .Where(f => f.Properties.Timestamp >= cutoff)
                .GroupBy(f => f.Properties.StationId!)
                .Select(g => g
                    .OrderByDescending(f => CompletenessScore(f.Properties))
                    .ThenByDescending(f => IsHourlyReport(f.Properties))
                    .ThenByDescending(f => f.Properties.Timestamp)
                    .First())
                .OrderByDescending(f => CompletenessScore(f.Properties))
                .ThenBy(f => DistanceSq(f.Geometry, lat, lon))
                .First();

            logger.LogInformation("NWS zone pick: {Station} (score {Score}, hourly {Hourly}, at {Time})",
                best.Properties.StationId, CompletenessScore(best.Properties),
                IsHourlyReport(best.Properties), best.Properties.Timestamp);
            return (best.Properties.StationId!, best.Properties);
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException)
        {
            logger.LogWarning(ex, "NWS zone observations failed for {Zone}; falling back to station list", zoneUrl);
            return null;
        }
    }

    // Fallback: latest observation from the 5 nearest stations (fetched in parallel), best completeness wins.
    private async Task<(string StationId, NwsObservationProperties Props)?> GetBestFromStationListAsync(
        HttpClient client, string stationsUrl, CancellationToken ct)
    {
        var stations = await client.GetFromJsonAsync<NwsStationsResponse>(stationsUrl, ct);
        if (stations is null)
        {
            logger.LogWarning("NWS stations response was null for {Url}", stationsUrl);
            return null;
        }

        var ids = stations.Features
            .Select(s => s.Properties.StationIdentifier)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Take(5)
            .ToList();

        var results = await Task.WhenAll(ids.Select(async id =>
        {
            try
            {
                var observation = await client.GetFromJsonAsync<NwsObservationResponse>(
                    $"stations/{Uri.EscapeDataString(id)}/observations/latest", ct);
                return (StationId: id, Props: observation?.Properties);
            }
            catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException)
            {
                logger.LogWarning(ex, "NWS latest observation failed for station {StationId}", id);
                return (StationId: id, Props: (NwsObservationProperties?)null);
            }
        }));

        // Stations come sorted by distance and OrderBy is stable, so ties keep the nearest one.
        var best = results
            .Where(r => r.Props is not null)
            .OrderByDescending(r => CompletenessScore(r.Props!))
            .FirstOrDefault();

        return best.Props is null ? null : (best.StationId, best.Props);
    }

    // Temperature dominates; each other populated field adds one point.
    private static int CompletenessScore(NwsObservationProperties p) =>
        (p.Temperature?.Value is not null ? 10 : 0)
        + (p.RelativeHumidity?.Value is not null ? 1 : 0)
        + (p.WindSpeed?.Value is not null ? 1 : 0)
        + (p.WindDirection?.Value is not null ? 1 : 0)
        + (!string.IsNullOrWhiteSpace(p.TextDescription) ? 1 : 0);

    // Squared distance in degrees (lon scaled by cos(lat)) — good enough to rank nearby points.
    private static double DistanceSq(NwsPointGeometry? geometry, double lat, double lon)
    {
        if (geometry is null || geometry.Coordinates.Count < 2)
            return double.MaxValue;

        var dLon = (geometry.Coordinates[0] - lon) * Math.Cos(lat * Math.PI / 180);
        var dLat = geometry.Coordinates[1] - lat;
        return dLat * dLat + dLon * dLon;
    }

    private static string GetDayName(int index)
    {
        var day = DateTime.UtcNow.AddDays(index);
        return index == 0 ? "Today" : day.ToString("ddd");
    }
}
