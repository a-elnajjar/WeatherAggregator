using Microsoft.Extensions.Logging;

namespace WeatherAggregator;

public class WeatherService : IWeatherService
{   
     //Mark: properties
    private readonly INwsProvider nws;
    private readonly ILogger<WeatherService> logger;
    //Mark: constructor
    public WeatherService(INwsProvider nws, ILogger<WeatherService> logger)
    {
        this.nws = nws;
        this.logger = logger;
    }

    //Mark: methods
    public async Task<WeatherObservation?> GetCurrentAsync(double lat, double lon)
    {
        try
        {
            return await nws.GetCurrentAsync(lat, lon);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get weather for ({Lat}, {Lon})", lat, lon);
            return null;
        }
    }
}