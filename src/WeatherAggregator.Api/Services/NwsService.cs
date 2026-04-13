using Microsoft.Extensions.Caching.Memory;
using WeatherAggregator.DTOs.External;

namespace WeatherAggregator;

public class NwsService : INwsService
{
    private readonly IHttpClientFactory _factory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<NwsService> _logger;

    public NwsService(IHttpClientFactory factory, IMemoryCache cache, ILogger<NwsService> logger)
    {
        _factory = factory;
        _cache = cache;
        _logger = logger;
    }

    public async Task<WeatherObservation?> GetCurrentAsync(double lat, double lon)
    {
        var cacheKey = $"nws-{lat:F2}-{lon:F2}";
        if (_cache.TryGetValue(cacheKey, out WeatherObservation? cached))
        {
            _logger.LogInformation("NWS cache hit for ({Lat}, {Lon})", lat, lon);
            return cached;
        }

        var client = _factory.CreateClient("NWS");

        //setup location 
        var point = await client.GetFromJsonAsync<NwsPointResponse>($"points/{lat:F4},{lon:F4}");
        var stationsUrl = point!.Properties.ObservationStations;
        var forecastUrl  = point.Properties.ForecastHourly;

        //get station id 
        var stations  = await client.GetFromJsonAsync<NwsStationsResponse>(stationsUrl);
        var stationId = stations!.Features[0].Properties.StationIdentifier;

       //get latest observation
        var observation = await client.GetFromJsonAsync<NwsObservationResponse>(
            $"stations/{stationId}/observations/latest");
        var obsProps = observation!.Properties;

        //get forecast
        var forecast = await client.GetFromJsonAsync<NwsForecastResponse>(forecastUrl);
        var periods = forecast!.Properties.Periods
            .Take(6)
            .Select((p, i) => new ForecastPeriod(
                Name:          string.IsNullOrEmpty(p.Name) ? GetDayName(i) : p.Name,
                Temperature:   p.Temperature,
                WindSpeed:     p.WindSpeed,
                WindDirection: p.WindDirection,
                Description:   p.ShortForecast
            ))
            .ToList();
        
        //result
        var obs = new WeatherObservation(
            Source:        "weather.gov",
            Location:      stationId,
            Temperature:   obsProps.Temperature?.Value,
            WindSpeed:     obsProps.WindSpeed?.Value?.ToString("F1"),
            WindDirection: obsProps.WindDirection?.Value?.ToString("F0"),
            Humidity:      obsProps.RelativeHumidity?.Value,
            Description:   obsProps.TextDescription,
            ObservedAt:    DateTime.UtcNow,
            Forecasts:     periods
        );

        _logger.LogInformation("NWS data fetched for station {StationId}", stationId);
        _cache.Set(cacheKey, obs, TimeSpan.FromMinutes(10));
        return obs;
    }

    private static string GetDayName(int index)
    {
        var day = DateTime.UtcNow.AddDays(index);
        return index == 0 ? "Today" : day.ToString("ddd");
    }
}
