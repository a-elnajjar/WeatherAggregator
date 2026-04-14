using WeatherAggregator.Models;

namespace WeatherAggregator.Services;

public interface INwsProvider
{
    Task<WeatherObservation?> GetCurrentAsync(double lat, double lon);
}