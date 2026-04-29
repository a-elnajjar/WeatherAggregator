using Microsoft.Extensions.Logging;
using WeatherAggregator.DTOs;
using WeatherAggregator.Models;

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
                "us" or "usa" => await nws.GetCurrentAsync(lat, lon),
                _ => null
            };
            if (result is null)
                return null;
                
            //TODO: CREATE MAPPER FOR THIS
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

    public async Task<WeatherForecastDto?> GetForecastAsync(string country, double lat, double lon)
    {
        try
        {
            var result = country.ToLower() switch
            {
                "ca" or "canada" => await envCanada.GetCurrentAsync(lat, lon),
                "us" or "usa" => await nws.GetCurrentAsync(lat, lon),
                _ => null
            };
            if (result is null)
                return null;
            //TODO: CREATE MAPPER FOR THIS
			ForecastPeriodDto[] periods = result.Forecasts.Select(f => new ForecastPeriodDto(
					f.Name,
					f.Temperature,
					f.WindSpeed,
					f.WindDirection,
					f.Description
				)).ToArray();

			return new WeatherForecastDto(
                result.Source,
                result.Location,
                periods
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get weather for ({Lat}, {Lon})", lat, lon);
            return null;
        }
    }
}