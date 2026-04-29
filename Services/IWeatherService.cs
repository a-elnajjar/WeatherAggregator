namespace WeatherAggregator;

public interface IWeatherService
{
    Task<WeatherObservation> GetCurrentAsync(double lat, double lon);
    Task<WeatherObservation?> GetForecastAsync(string country, double lat, double lon);
}
