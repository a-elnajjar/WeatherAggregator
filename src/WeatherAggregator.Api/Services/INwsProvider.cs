namespace WeatherAggregator;

public interface INwsProvider
{
    Task<WeatherObservation?> GetCurrentAsync(double lat, double lon);
}