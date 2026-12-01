using Microsoft.Extensions.Caching.Memory;
using WeatherAggregator.DTOs.External;
using WeatherAggregator.Models;

namespace WeatherAggregator.Services;

public class NwsProvider : INwsProvider
{
    private readonly IHttpClientFactory factory;
    private readonly IMemoryCache cache;
    private readonly ILogger<NwsProvider> logger;
    private readonly SemaphoreSlim fetchLock = new(1, 1);

    public NwsProvider(IHttpClientFactory factory, IMemoryCache cache, ILogger<NwsProvider> logger)
    {
        this.factory = factory;
        this.cache = cache;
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

        await fetchLock.WaitAsync();
        try
        {
            if (cache.TryGetValue(cacheKey, out cached))
            {
                logger.LogInformation("NWS cache hit for ({Lat}, {Lon})", lat, lon);
                return cached;
            }

            var client = factory.CreateClient("NWS");

            var point = await client.GetFromJsonAsync<NwsPointResponse>($"points/{lat:F4},{lon:F4}");
            if (point is null)
                {
                    logger.LogWarning("NWS points response was null for ({Lat}, {Lon})", lat, lon);
                    return null;
                }
            var stationsUrl = point.Properties.ObservationStations;
            var forecastUrl = point.Properties.ForecastHourly;

            var stations = await client.GetFromJsonAsync<NwsStationsResponse>(stationsUrl);

            if( stations is null ){
                    logger.LogWarning("stations is null", stations);
                    return null;
            }
            string? stationId = null;
            NwsObservationProperties? obsProps = null;

            foreach (var station in stations.Features.Take(5))
            {
                var candidateId = station.Properties.StationIdentifier;
                if (string.IsNullOrWhiteSpace(candidateId))
                {
                    logger.LogWarning("NWS station has no identifier");
                    continue;
                }

                var observation = await client.GetFromJsonAsync<NwsObservationResponse>(
                    $"stations/{Uri.EscapeDataString(candidateId)}/observations/latest");

                if (observation?.Properties is null)
                {
                    logger.LogWarning("NWS observation was empty for station {StationId}", candidateId);
                    continue;
                }

                // Keep the first observation as a fallback if none has temperature.
                if (obsProps is null || observation.Properties.Temperature?.Value is not null)
                {
                    stationId = candidateId;
                    obsProps = observation.Properties;
                }

                if (observation.Properties.Temperature?.Value is not null)
                    break;
            }

            if (stationId is null || obsProps is null)
            {
                logger.LogWarning("No NWS observations found for ({Lat}, {Lon})", lat, lon);
                return null;
            }

            var forecast = await client.GetFromJsonAsync<NwsForecastResponse>(forecastUrl);
            var periods = forecast!.Properties.Periods
                .Take(6)
                .Select((p, i) => new ForecastPeriod(
                    Name:          string.IsNullOrEmpty(p.Name) ? GetDayName(i) : p.Name,
                    Temperature:   TemperatureConverter.ToCelsius(p.Temperature, p.TemperatureUnit),
                    WindSpeed:     p.WindSpeed,
                    WindDirection: p.WindDirection,
                    Description:   p.ShortForecast
                ))
                .ToList();

            var obs = new WeatherObservation(
                Source:        "weather.gov",
                Location:      stationId,
                Temperature:   TemperatureConverter.ToCelsius(obsProps.Temperature?.Value, obsProps.Temperature?.UnitCode),
                WindSpeed:     obsProps.WindSpeed?.Value?.ToString("F1"),
                WindDirection: obsProps.WindDirection?.Value?.ToString("F0"),
                Humidity:      obsProps.RelativeHumidity?.Value,
                Description:   obsProps.TextDescription,
                ObservedAt:    DateTime.UtcNow,
                Forecasts:     periods
            );

            logger.LogInformation("NWS data fetched for station {StationId}", stationId);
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

    private static string GetDayName(int index)
    {
        var day = DateTime.UtcNow.AddDays(index);
        return index == 0 ? "Today" : day.ToString("ddd");
    }
}
