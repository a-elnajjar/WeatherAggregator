using Microsoft.Extensions.Logging;
using WeatherAggregator.DTOs;

namespace WeatherAggregator;

public class WeatherService : IWeatherService
{
    private readonly INwsProvider nws;
    private readonly ILogger<WeatherService> logger;

    public WeatherService(INwsProvider nws, ILogger<WeatherService> logger)
    {
        this.nws = nws;
        this.logger = logger;
    }

    public async Task<WeatherCurrentDto?> GetCurrentAsync(double lat, double lon)
    {
        try
        {
            var result = await nws.GetCurrentAsync(lat, lon);
            if (result is null)
                return null;

            return new WeatherCurrentDto(
                result.Source,
                result.Location,
                result.Temperature,
                result.WindSpeed,
                result.WindDirection,
                result.Humidity,
                result.Description,
                result.ObservedAt
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get weather for ({Lat}, {Lon})", lat, lon);
            return null;
        }
    }
}