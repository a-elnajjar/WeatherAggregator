using WeatherAggregator.DTOs;

namespace WeatherAggregator.Services;

public interface IWeatherService
{
    Task<WeatherCurrentDto?> GetCurrentAsync(string country, double lat, double lon);
    Task<WeatherForecastDto?> GetForecastAsync(string country, double lat, double lon);
}
