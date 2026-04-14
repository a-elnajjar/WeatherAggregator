
public interface IEnvCanadaProvider : IWeatherProvider<WeatherForecast>
{
    Task<WeatherForecast?> GetForecastAsync(double lat, double lon);
}