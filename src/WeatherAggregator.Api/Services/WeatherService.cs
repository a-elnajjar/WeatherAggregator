using Microsoft.Extensions.Logging;
using WeatherAggregator.DTOs;
using WeatherAggregator.Mappers;

namespace WeatherAggregator.Services;

public class WeatherService : IWeatherService
{
    private readonly INwsProvider nws;
    private readonly IEnvCanadaProvider envCanada;
    private readonly ILogger<WeatherService> logger;

    public WeatherService(INwsProvider nws, IEnvCanadaProvider envCanada, ILogger<WeatherService> logger)
    {
        this.nws = nws;
        this.envCanada = envCanada;
        this.logger = logger;
    }

    public async Task<WeatherCurrentDto?> GetCurrentAsync(string country, double lat, double lon)
    {
        try
        {
            var result = country.ToLower() switch
            {
                "ca" or "canada" => await envCanada.GetCurrentAsync(lat, lon),
                "us" or "usa"    => await nws.GetCurrentAsync(lat, lon),
                _                => null
            };
            return result?.ToCurrentDto();
        }
        catch (SourceCoolingDownException)
        {
            throw; // the controller turns this into a 503 with Retry-After
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get current weather for ({Lat}, {Lon})", lat, lon);
            return null;
        }
    }

    public async Task<WeatherForecastDto?> GetForecastAsync(string country, double lat, double lon)
    {
        try
        {
            var result = country.ToLower() switch
            {
                "ca" or "canada" => await envCanada.GetForecastAsync(lat, lon),
                "us" or "usa"    => await nws.GetForecastAsync(lat, lon),
                _                => null
            };
            return result?.ToForecastDto();
        }
        catch (SourceCoolingDownException)
        {
            throw; // the controller turns this into a 503 with Retry-After
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get forecast for ({Lat}, {Lon})", lat, lon);
            return null;
        }
    }
}
