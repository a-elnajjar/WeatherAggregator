using WeatherAggregator.DTOs;

namespace WeatherAggregator;

public interface IWeatherService
{
    Task<WeatherCurrentDto?> GetCurrentAsync(double lat, double lon);
    Task<WeatherForecastDto?> GetForecastAsync(double lat, double lon);
}
