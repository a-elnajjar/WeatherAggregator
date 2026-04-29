using WeatherAggregator.Models;

namespace WeatherAggregator.Services;

public interface INwsProvider : IWeatherProvider<WeatherObservation>
{
    Task<WeatherObservation?> GetCurrentAsync(double lat, double lon);
}