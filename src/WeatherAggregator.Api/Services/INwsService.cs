namespace WeatherAggregator;

public interface INwsService
{
    Task<WeatherObservation?> GetCurrentAsync(double lat, double lon);
}