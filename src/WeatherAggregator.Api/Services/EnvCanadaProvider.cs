using Microsoft.Extensions.Caching.Memory;
using System.Net.Http.Json;
using WeatherAggregator.DTOs.External;
using WeatherAggregator.Models;

namespace WeatherAggregator.Services;

public class EnvCanadaProvider(IHttpClientFactory factory, IMemoryCache cache, ILogger<EnvCanadaProvider> logger) : IEnvCanadaProvider
{
    private readonly SemaphoreSlim fetchLock = new(1, 1);
    public async Task<WeatherObservation?> GetCurrentAsync(double lat, double lon)
    {
        var cacheKey = $"ec-{lat:F2}-{lon:F2}";
        if (cache.TryGetValue(cacheKey, out WeatherObservation? cached))
        {
            logger.LogInformation("EC Canada cache hit for ({Lat}, {Lon})", lat, lon);
            return cached;
        }

        await fetchLock.WaitAsync();
        try
        {
            if (cache.TryGetValue(cacheKey, out cached))
            {
                logger.LogInformation("EC Canada cache hit for ({Lat}, {Lon})", lat, lon);
                return cached;
            }

        var client = factory.CreateClient("EcCanada");

        var bbox = $"{lon - 0.5:F4},{lat - 0.5:F4},{lon + 0.5:F4},{lat + 0.5:F4}";
        var url = $"collections/swob-realtime/items?limit=1&f=json&bbox={bbox}";

        var response = await client.GetAsync(url);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            logger.LogError("EC Canada API returned {Status} for ({Lat}, {Lon}). Body: {Body}",
                (int)response.StatusCode, lat, lon, body);
            return null;
        }

        var observations = await response.Content.ReadFromJsonAsync<EcObservationCollection>();

        if (observations?.Features is null || observations.Features.Count == 0)
        {
            logger.LogWarning("No EC Canada stations found near ({Lat}, {Lon})", lat, lon);
            return null;
        }

        var props = observations.Features[0].Properties;

        var obs = new WeatherObservation(
            Source:        "weather.gc.ca",
            Location:      props.StationName ?? $"{lat:F4},{lon:F4}",
            Temperature:   props.Temperature,
            WindSpeed:     props.WindSpeed?.ToString("F1"),
            WindDirection: props.WindDirection?.ToString("F0"),
            Humidity:      props.RelativeHumidity,
            Description:   props.PresentWeather,
            ObservedAt:    DateTime.TryParse(props.ObservationTime, out var dt) ? dt : DateTime.UtcNow,
            Forecasts:     []
        );

        logger.LogInformation("EC Canada data fetched for station {Station}", obs.Location);
        cache.Set(cacheKey, obs, TimeSpan.FromMinutes(10));
        return obs;
        }
        finally
        {
            fetchLock.Release();
        }
    }

    public Task<WeatherObservation?> GetWeatherAsync(double lat, double lon) => GetCurrentAsync(lat, lon);
}
