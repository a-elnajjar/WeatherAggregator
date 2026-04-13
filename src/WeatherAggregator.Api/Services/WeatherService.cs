using  weatherAggregator;

namespace WeatherAggregator.Api.Services;

public class WeatherService : IWeatherService
{
    private readonly INwsService nws;
    private  readonly ILogger<WeatherService> logger;
    private readonly IHttpClientFactory factory;
    private readonly IMemoryCache cache;


    public WeatherService(INwsService nws, ILogger<WeatherService> logger, IHttpClientFactory factory, IMemoryCache cache)
    {
        this.nws = nws;
        this.factory = factory;
        this.cache = cache;
        this.logger = logger;
    }

    public Task<WeatherObservation?> GetCurrentAsync(double lat, double lon)
    {
        try
        {
            var reault = nws.GetCurrentAsync(lat, lon);
            return reault  ?? throw new Exception("NWS returned null");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get weather for ({Lat}, {Lon})", lat, lon);
            return Task.FromResult<WeatherObservation?>(null);
        }
    }
}