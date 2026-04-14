public interface IWeatherProvider<T>
{
    Task<T> GetWeatherAsync(double lat, double lon);
}