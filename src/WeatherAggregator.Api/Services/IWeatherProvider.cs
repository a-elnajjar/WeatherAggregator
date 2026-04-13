namespace WeatherAggregator;

public interface IWeatherService
{
    Task<WeatherObservation?> GetCurrentAsync(double lat, double lon);
}
