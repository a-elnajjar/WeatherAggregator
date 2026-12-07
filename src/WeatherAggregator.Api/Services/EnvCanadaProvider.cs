using Microsoft.Extensions.Caching.Memory;
using System.Globalization;
using System.Net.Http.Json;
using WeatherAggregator.DTOs.External;
using WeatherAggregator.Models;

namespace WeatherAggregator.Services;

public class EnvCanadaProvider(IHttpClientFactory factory, IMemoryCache cache, UpstreamBackOff backOff, ILogger<EnvCanadaProvider> logger) : IEnvCanadaProvider
{
    // Current and forecast share one failure record: both calls go to the same host (research.md D3).
    private const string Source = "weather.gc.ca";

    private readonly SemaphoreSlim fetchLock = new(1, 1);

    public async Task<WeatherObservation?> GetCurrentAsync(double lat, double lon)
    {
        var cacheKey = $"ec-current-{lat:F2}-{lon:F2}";
        if (cache.TryGetValue(cacheKey, out WeatherObservation? cached))
        {
            logger.LogInformation("EC Canada cache hit for ({Lat}, {Lon})", lat, lon);
            return cached;
        }

        // Fast path: a cooling-down location answers without waiting on the lock (SC-002).
        backOff.ThrowIfCoolingDown(Source, lat, lon);

        await fetchLock.WaitAsync();
        try
        {
            if (cache.TryGetValue(cacheKey, out cached))
            {
                logger.LogInformation("EC Canada cache hit for ({Lat}, {Lon})", lat, lon);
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
                backOff.RecordFailure(Source, lat, lon);
                throw;
            }

            if (obs is null)
            {
                backOff.RecordFailure(Source, lat, lon);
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

    public async Task<WeatherObservation?> GetForecastAsync(double lat, double lon)
    {
        var cacheKey = $"ec-forecast-{lat:F2}-{lon:F2}";
        if (cache.TryGetValue(cacheKey, out WeatherObservation? cached))
        {
            logger.LogInformation("EC Canada forecast cache hit for ({Lat}, {Lon})", lat, lon);
            return cached;
        }

        await fetchLock.WaitAsync();
        try
        {
            if (cache.TryGetValue(cacheKey, out cached))
            {
                logger.LogInformation("EC Canada forecast cache hit for ({Lat}, {Lon})", lat, lon);
                return cached;
            }

            // Requests that waited on the lock re-check the cooldown set by the leader.
            backOff.ThrowIfCoolingDown(Source, lat, lon);

            WeatherObservation? obs;
            try
            {
                obs = await FetchForecastAsync(lat, lon);
            }
            catch
            {
                backOff.RecordFailure(Source, lat, lon);
                throw;
            }

            if (obs is null)
            {
                backOff.RecordFailure(Source, lat, lon);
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

    private async Task<WeatherObservation?> FetchCurrentAsync(double lat, double lon)
    {
        using var budget = new CancellationTokenSource(backOff.CallTimeout);
        var ct = budget.Token;

        var client = factory.CreateClient("EcCanada");
        var bbox = $"{lon - 0.5:F4},{lat - 0.5:F4},{lon + 0.5:F4},{lat + 0.5:F4}";
        // Newest first; without sortby the API returns arbitrary (often weeks-old) records.
        var response = await client.GetAsync(
            $"collections/swob-realtime/items?f=json&limit=100&sortby=-date_tm-value&bbox={bbox}", ct);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            logger.LogError("EC Canada API returned {Status} for ({Lat}, {Lon}). Body: {Body}",
                (int)response.StatusCode, lat, lon, body);
            return null;
        }

        var observations = await response.Content.ReadFromJsonAsync<EcObservationCollection>(ct);
        if (observations?.Features is null || observations.Features.Count == 0)
        {
            logger.LogWarning("No EC Canada stations found near ({Lat}, {Lon})", lat, lon);
            return null;
        }

        // Records are newest first, so the first one per station is its latest observation.
        // Pick the nearest station that actually reports a temperature.
        var nearest = observations.Features
            .Where(f => f.Properties.Temperature is not null)
            .GroupBy(f => f.Properties.StationName)
            .Select(g => g.First())
            .OrderBy(f => DistanceSq(f.Geometry, lat, lon))
            .FirstOrDefault() ?? observations.Features[0];

        var props = nearest.Properties;
        var obs = new WeatherObservation(
            Source:        Source,
            Location:      props.StationName ?? $"{lat:F4},{lon:F4}",
            Temperature:   TemperatureConverter.ToCelsius(props.Temperature, props.TemperatureUnit),
            WindSpeed:     props.WindSpeed, // SWOB reports km/h
            WindDirection: WindSpeedConverter.DirectionOrNullIfCalm(props.WindSpeed, props.WindDirection),
            Humidity:      props.RelativeHumidity,
            Description:   props.PresentWeather,
            ObservedAt:    DateTime.TryParse(props.ObservationTime, CultureInfo.InvariantCulture,
                               DateTimeStyles.AdjustToUniversal, out var dt) ? dt : DateTime.UtcNow,
            Forecasts:     []
        );

        logger.LogInformation("EC Canada current data fetched for station {Station}", obs.Location);
        return obs;
    }

    private async Task<WeatherObservation?> FetchForecastAsync(double lat, double lon)
    {
        using var budget = new CancellationTokenSource(backOff.CallTimeout);
        var ct = budget.Token;

            var client = factory.CreateClient("EcCanada");
            var bbox = $"{lon - 0.5:F4},{lat - 0.5:F4},{lon + 0.5:F4},{lat + 0.5:F4}";
            var response = await client.GetAsync($"collections/citypageweather-realtime/items?f=json&lang=en&bbox={bbox}");

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                logger.LogError("EC Canada forecast API returned {Status} for ({Lat}, {Lon}). Body: {Body}",
                    (int)response.StatusCode, lat, lon, body);
                return null;
            }

            var cities = await response.Content.ReadFromJsonAsync<EcCityPageCollection>();
            var city = cities?.Features
                .Where(f => f.Properties.ForecastGroup?.Forecasts.Count > 0)
                .OrderBy(f => DistanceSq(f.Geometry, lat, lon))
                .FirstOrDefault();

            if (city is null)
            {
                logger.LogWarning("No EC Canada forecast found near ({Lat}, {Lon})", lat, lon);
                return null;
            }

            var periods = city.Properties.ForecastGroup!.Forecasts.Take(6).Select(f =>
            {
                var wind = f.Winds?.Periods.FirstOrDefault();
                var temperature = f.Temperatures?.Temperature.FirstOrDefault();
                return new ForecastPeriod(
                    Name:          f.Period?.TextForecastName?.En ?? "Unknown",
                    Temperature:   TemperatureConverter.ToCelsius(temperature?.Value?.En, temperature?.Units?.En),
                    WindSpeed:     wind?.Speed?.Value?.En, // km/h
                    WindDirection: WindSpeedConverter.CompassToDegrees(wind?.Direction?.En),
                    Description:   f.TextSummary?.En
                );
            }).ToList();

            var obs = new WeatherObservation(
                Source:        "weather.gc.ca",
                Location:      city.Properties.Name?.En ?? $"{lat:F4},{lon:F4}",
                Temperature:   null,
                WindSpeed:     null,
                WindDirection: null,
                Humidity:      null,
                Description:   null,
                ObservedAt:    DateTime.UtcNow,
                Forecasts:     periods
            );

            logger.LogInformation("EC Canada forecast fetched for {City}", obs.Location);
            cache.Set(cacheKey, obs, TimeSpan.FromMinutes(10));
            return obs;
        }
        finally
        {
            fetchLock.Release();
        }
    }

    // Squared distance in degrees (lon scaled by cos(lat)) — good enough to rank nearby points.
    private static double DistanceSq(EcPointGeometry? geometry, double lat, double lon)
    {
        if (geometry is null || geometry.Coordinates.Count < 2)
            return double.MaxValue;

        var dLon = (geometry.Coordinates[0] - lon) * Math.Cos(lat * Math.PI / 180);
        var dLat = geometry.Coordinates[1] - lat;
        return dLat * dLat + dLon * dLon;
    }
}
