using WeatherAggregator.Models;

namespace WeatherAggregator.Services;

public interface IWeatherProvider
{
    Task<WeatherObservation?> GetCurrentAsync(double lat, double lon);
    Task<WeatherObservation?> GetForecastAsync(double lat, double lon);
}
