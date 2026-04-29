using Microsoft.Extensions.Caching.Memory;
using WeatherAggregator.DTOs.External;
using WeatherAggregator.Models;

namespace WeatherAggregator.Services;

public class NwsProvider : INwsProvider
{  
    //Mark: properties

    private readonly IHttpClientFactory factory;
    private readonly IMemoryCache cache;
    private readonly ILogger<NwsProvider> logger;
    private readonly SemaphoreSlim fetchLock = new(1, 1);


    //Mark: constructor
    public NwsProvider(IHttpClientFactory factory, IMemoryCache cache, ILogger<NwsProvider> logger)
    {
        this.factory = factory;
        this.cache = cache;
        this.logger = logger;
    }

    //Mark: methods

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

        logger.LogInformation("NWS data fetched for station {StationId}", stationId);
        cache.Set(cacheKey, obs, TimeSpan.FromMinutes(10));
        return obs;
        }
        finally
        {
            fetchLock.Release();
        }
    }

    public Task<WeatherObservation?> GetWeatherAsync(double lat, double lon) => GetCurrentAsync(lat, lon);

    //Mark: private methods
    //Helper to get day name for forecast periods
    //NWS hourly forecast doesn't always include day names, so we generate them based on the current date
    private static string GetDayName(int index)
    {
        var day = DateTime.UtcNow.AddDays(index);
        return index == 0 ? "Today" : day.ToString("ddd");
    }
}
