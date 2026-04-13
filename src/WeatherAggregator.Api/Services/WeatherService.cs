using Microsoft.Extensions.Logging;

namespace WeatherAggregator;

public class WeatherService : IWeatherService
{   
     //Mark: properties
    private readonly INwsService _nws;
    private readonly ILogger<WeatherService> _logger;
    //Mark: constructor
    public WeatherService(INwsService nws, ILogger<WeatherService> logger)
    {
        _nws = nws;
        _logger = logger;
    }

    //Mark: methods
    public async Task<WeatherObservation?> GetCurrentAsync(double lat, double lon)
    {
        try
        {
            return await _nws.GetCurrentAsync(lat, lon);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get weather for ({Lat}, {Lon})", lat, lon);
            return null;
        }
    }
}