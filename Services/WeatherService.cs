using Microsoft.Extensions.Caching.Memory;
using WeatherAggregator.DTOs.External;

namespace WeatherAggregator;

public class WeatherService : IWeatherService
{
    private readonly IHttpClientFactory _factory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<WeatherService> _logger;

    public WeatherService(IHttpClientFactory factory, IMemoryCache cache, ILogger<WeatherService> logger)
    {
        _factory = factory;
        _cache = cache;
        _logger = logger;
    }

    public async Task<WeatherObservation> GetCurrentAsync(double lat, double lon)
    {
        var nwsTask = GetNwsAsync(lat, lon);
        var envCanadaTask = GetEnvCanadaAsync(lat, lon);

        WeatherObservation? nws = null;
        WeatherObservation? envCanada = null;

        try { nws = await nwsTask; }
        catch (Exception ex) { _logger.LogError(ex, "NWS source failed for ({Lat}, {Lon})", lat, lon); }

        try { envCanada = await envCanadaTask; }
        catch (Exception ex) { _logger.LogError(ex, "Environment Canada source failed for ({Lat}, {Lon})", lat, lon); }

        return nws ?? envCanada ?? throw new Exception("No weather data available from any source");
    }

    private async Task<WeatherObservation?> GetNwsAsync(double lat, double lon)
    {
        var cacheKey = $"nws-{lat:F2}-{lon:F2}";
        if (_cache.TryGetValue(cacheKey, out WeatherObservation? cached))
        {
            _logger.LogInformation("NWS cache hit for ({Lat}, {Lon})", lat, lon);
            return cached;
        }

        var client = _factory.CreateClient("NWS");

        var point = await client.GetFromJsonAsync<NwsPointResponse>($"points/{lat:F4},{lon:F4}");
        var stationsUrl = point!.Properties.ObservationStations;
        var forecastUrl = point.Properties.ForecastHourly;

        var stations = await client.GetFromJsonAsync<NwsStationsResponse>(stationsUrl);
        var stationId = stations!.Features[0].Properties.StationIdentifier;

        var observation = await client.GetFromJsonAsync<NwsObservationResponse>(
            $"stations/{stationId}/observations/latest");
        var obsProps = observation!.Properties;

        var forecast = await client.GetFromJsonAsync<NwsForecastResponse>(forecastUrl);
        var periods = forecast!.Properties.Periods
            .Take(6)
            .Select((p, index) => new ForecastPeriod(
                Name: string.IsNullOrEmpty(p.Name) ? GetDayName(index) : p.Name,
                Temperature: p.Temperature,
                WindSpeed: p.WindSpeed,
                WindDirection: p.WindDirection,
                Description: p.ShortForecast
            ))
            .ToList();

        var obs = new WeatherObservation(
            Source: "weather.gov",
            Location: stationId,
            Temperature: obsProps.Temperature?.Value,
            WindSpeed: obsProps.WindSpeed?.Value?.ToString("F1"),
            WindDirection: obsProps.WindDirection?.Value?.ToString("F0"),
            Humidity: obsProps.RelativeHumidity?.Value,
            Description: obsProps.TextDescription,
            ObservedAt: DateTime.UtcNow,
            Forecasts: periods
        );

        _logger.LogInformation("NWS data fetched for station {StationId}", stationId);
        _cache.Set(cacheKey, obs, TimeSpan.FromMinutes(10));
        return obs;
    }

    private async Task<WeatherObservation?> GetEnvCanadaAsync(double lat, double lon)
    {
        var cacheKey = $"eccc-{lat:F2}-{lon:F2}";
        if (_cache.TryGetValue(cacheKey, out WeatherObservation? cached))
        {
            _logger.LogInformation("Environment Canada cache hit for ({Lat}, {Lon})", lat, lon);
            return cached;
        }

        var client = _factory.CreateClient("EnvCanada");

        var url = $"collections/swob-realtime/items?" +
                  $"bbox={lon - 1.0:F4},{lat - 1.0:F4},{lon + 1.0:F4},{lat + 1.0:F4}" +
                  $"&f=json&limit=1";

        var collection = await client.GetFromJsonAsync<EnvCanadaFeatureCollection>(url);
        if (collection!.Features.Count == 0)
        {
            _logger.LogWarning("No Environment Canada stations found near ({Lat}, {Lon})", lat, lon);
            return null;
        }

        var p = collection.Features[0].Properties;
        var forecasts = await GetEnvCanadaForecastsAsync(client, lat, lon);

        var obs = new WeatherObservation(
            Source: "Environment Canada",
            Location: p.StnNam ?? "Unknown",
            Temperature: p.AirTemp,
            WindSpeed: p.WindSpeed?.ToString("F1"),
            WindDirection: p.WindDirection?.ToString("F0"),
            Humidity: p.RelativeHumidity,
            Description: null,
            ObservedAt: DateTime.UtcNow,
            Forecasts: forecasts
        );

        _logger.LogInformation("Environment Canada data fetched for station {Station}", p.StnNam);
        _cache.Set(cacheKey, obs, TimeSpan.FromMinutes(10));
        return obs;
    }

    private async Task<List<ForecastPeriod>> GetEnvCanadaForecastsAsync(HttpClient client, double lat, double lon)
    {
        var url = $"collections/citypageweather-realtime/items?" +
                  $"bbox={lon - 1.0:F4},{lat - 1.0:F4},{lon + 1.0:F4},{lat + 1.0:F4}" +
                  $"&f=json&limit=1";

        var response = await client.GetFromJsonAsync<EnvCanadaCityPageResponse>(url);
        var forecasts = response?.Features.FirstOrDefault()?.Properties.ForecastGroup?.Forecasts;

        if (forecasts is null || forecasts.Count == 0)
        {
            _logger.LogWarning("No Environment Canada forecast data found near ({Lat}, {Lon})", lat, lon);
            return new List<ForecastPeriod>();
        }

        return forecasts
            .Take(6)
            .Select((f, index) => new ForecastPeriod(
                Name: f.Period?.TextForecastName?.En ?? GetDayName(index),
                Temperature: f.Temperatures?.Temperature?.FirstOrDefault()?.Value?.En,
                WindSpeed: null,
                WindDirection: null,
                Description: f.CloudPrecip?.En
            ))
            .ToList();
    }

    public async Task<WeatherObservation?> GetForecastAsync(string country, double lat, double lon)
    {
        try
        {
            return country.ToLower() switch
            {
                "ca" or "canada" => await GetEnvCanadaAsync(lat, lon),
                "us" or "usa"    => await GetNwsAsync(lat, lon),
                _                => null
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get forecast for ({Lat}, {Lon})", lat, lon);
            return null;
        }
    }

    private static string GetDayName(int index)
    {
        var day = DateTime.UtcNow.AddDays(index);
        return index == 0 ? "Today" : day.ToString("ddd");
    }
}
