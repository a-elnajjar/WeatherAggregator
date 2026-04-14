using WeatherAggregator.DTOs;

namespace WeatherAggregator.Services;

public interface IWeatherService
{
    Task<WeatherCurrentDto?> GetCurrentAsync(double lat, double lon);
    Task<WeatherForecastDto?> GetForecastAsync(double lat, double lon);
}
