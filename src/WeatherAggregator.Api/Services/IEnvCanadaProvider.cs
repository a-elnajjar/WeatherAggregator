using WeatherAggregator.Models;

namespace WeatherAggregator.Services;

public interface IEnvCanadaProvider : IWeatherProvider<WeatherObservation>
{
    Task<WeatherObservation?> GetCurrentAsync(double lat, double lon);
}