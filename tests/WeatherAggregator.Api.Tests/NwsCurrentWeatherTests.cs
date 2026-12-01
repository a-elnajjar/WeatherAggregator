using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using WeatherAggregator.Models;
using WeatherAggregator.Services;

namespace WeatherAggregator.Api.Tests;

public class NwsCurrentWeatherTests
{
    [Fact]
    public async Task CurrentWeather_MapsAvailableMeasurementsFromNws()
    {
        const string observation = """
            {
              "properties": {
                "temperature": { "unitCode": "wmoUnit:degC", "value": 21.3 },
                "relativeHumidity": { "unitCode": "wmoUnit:percent", "value": 0 },
                "windSpeed": { "unitCode": "wmoUnit:km_h-1", "value": 12.5 },
                "windDirection": { "unitCode": "wmoUnit:degree_(angle)", "value": 270 },
                "textDescription": "Clear"
              }
            }
            """;

        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var client = CreateClient(observation);
        var provider = new NwsProvider(new TestHttpClientFactory(client), cache, NullLogger<NwsProvider>.Instance);
        var service = new WeatherService(provider, new UnusedEnvCanadaProvider(), NullLogger<WeatherService>.Instance);

        var result = await service.GetCurrentAsync("us", 40.7128, -74.0060);

        Assert.NotNull(result);
        Assert.Equal("weather.gov", result.Source);
        Assert.Equal("KNYC", result.Location);
        Assert.Equal(21.3, result.Temperature);
        Assert.Equal(0, result.Humidity);
        Assert.Equal(12.5.ToString("F1", CultureInfo.CurrentCulture), result.WindSpeed);
        Assert.Equal(270.0.ToString("F0", CultureInfo.CurrentCulture), result.WindDirection);
        Assert.Equal("Clear", result.Description);
    }

    [Fact]
    public async Task CurrentWeather_PreservesMissingAndNullMeasurements()
    {
        const string observation = """
            {
              "properties": {
                "temperature": null,
                "relativeHumidity": { "unitCode": "wmoUnit:percent" },
                "windSpeed": { "unitCode": "wmoUnit:km_h-1", "value": null },
                "textDescription": "Clear"
              }
            }
            """;

        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var client = CreateClient(observation);
        var provider = new NwsProvider(new TestHttpClientFactory(client), cache, NullLogger<NwsProvider>.Instance);
        var service = new WeatherService(provider, new UnusedEnvCanadaProvider(), NullLogger<WeatherService>.Instance);

        var result = await service.GetCurrentAsync("us", 40.7128, -74.0060);

        Assert.NotNull(result);
        Assert.Null(result.Temperature);
        Assert.Null(result.Humidity);
        Assert.Null(result.WindSpeed);
        Assert.Null(result.WindDirection);
        Assert.Equal("Clear", result.Description);
    }

    private static HttpClient CreateClient(string observation) =>
        new(new NwsResponseHandler(observation)) { BaseAddress = new Uri("https://api.weather.gov/") };

    private sealed class TestHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            Assert.Equal("NWS", name);
            return client;
        }
    }

    private sealed class NwsResponseHandler(string observation) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var json = request.RequestUri?.AbsolutePath switch
            {
                "/points/40.7128,-74.0060" => """
                    {"properties":{"observationStations":"https://api.weather.gov/gridpoints/OKX/33,42/stations",
                    "forecastHourly":"https://api.weather.gov/gridpoints/OKX/33,42/forecast/hourly"}}
                    """,
                "/gridpoints/OKX/33,42/stations" => """
                    {"features":[{"properties":{"stationIdentifier":"KNYC"}}]}
                    """,
                "/stations/KNYC/observations/latest" => observation,
                "/gridpoints/OKX/33,42/forecast/hourly" => """
                    {"properties":{"periods":[{"name":"","temperature":70,"temperatureUnit":"F","windSpeed":"5 mph",
                    "windDirection":"W","shortForecast":"Clear"}]}}
                    """,
                _ => throw new InvalidOperationException($"Unexpected NWS request: {request.RequestUri}")
            };

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/geo+json")
            });
        }
    }

    private sealed class UnusedEnvCanadaProvider : IEnvCanadaProvider
    {
        public Task<WeatherObservation?> GetCurrentAsync(double lat, double lon) =>
            throw new InvalidOperationException("The Canadian provider should not be called.");

        public Task<WeatherObservation?> GetForecastAsync(double lat, double lon) =>
            throw new InvalidOperationException("The Canadian provider should not be called.");
    }
}
