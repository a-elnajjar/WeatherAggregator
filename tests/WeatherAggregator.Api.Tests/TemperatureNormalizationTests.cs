using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using WeatherAggregator.Services;

namespace WeatherAggregator.Api.Tests;

public class TemperatureNormalizationTests
{
    [Theory]
    [InlineData(32, "F", 0)]
    [InlineData(-40, "F", -40)]
    [InlineData(20, "C", 20)]
    public async Task NwsForecast_UsesUpstreamUnit(double value, string unit, double expected)
    {
        var forecast = JsonSerializer.Serialize(new
        {
            properties = new
            {
                periods = new[]
                {
                    new { temperature = (double?)value, temperatureUnit = unit },
                    new { temperature = (double?)null, temperatureUnit = unit }
                }
            }
        });
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var client = CreateNwsClient(
            """{"properties":{"temperature":{"value":68,"unitCode":"wmoUnit:degF"}}}""",
            forecast);
        var provider = new NwsProvider(new TestHttpClientFactory(client), cache, TestBackOff.Create(cache), NullLogger<NwsProvider>.Instance);

        var observation = await provider.GetCurrentAsync(40.7128, -74.0060);
        var result = await provider.GetForecastAsync(40.7128, -74.0060);

        Assert.NotNull(observation);
        Assert.Equal(20, observation.Temperature);
        Assert.NotNull(result);
        Assert.Equal(expected, result.Forecasts[0].Temperature);
        Assert.Null(result.Forecasts[1].Temperature);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("K")]
    public async Task NwsForecast_RejectsMissingOrUnsupportedUnit(string? unit)
    {
        var forecast = unit is null
            ? """{"properties":{"periods":[{"temperature":70}]}}"""
            : JsonSerializer.Serialize(new
            {
                properties = new { periods = new[] { new { temperature = 70, temperatureUnit = unit } } }
            });
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var client = CreateNwsClient(
            """{"properties":{"temperature":{"value":10,"unitCode":"wmoUnit:degC"}}}""",
            forecast);
        var provider = new NwsProvider(new TestHttpClientFactory(client), cache, TestBackOff.Create(cache), NullLogger<NwsProvider>.Instance);

        await Assert.ThrowsAsync<InvalidDataException>(() => provider.GetCurrentAsync(40.7128, -74.0060));
    }

    [Fact]
    public async Task CanadaCurrentAndForecast_UseTemperatureUnits()
    {
        const string current = """
            {"features":[{"geometry":{"coordinates":[-75.6972,45.4215]},"properties":{
                "stn_nam-value":"Ottawa","air_temp":-4.5,"air_temp-uom":"°C"
            }}]}
            """;
        const string forecast = """
            {"features":[{"geometry":{"coordinates":[-75.6972,45.4215]},"properties":{
                "name":{"en":"Ottawa"},"forecastGroup":{"forecasts":[
                    {"temperatures":{"temperature":[{"units":{"en":"C"},"value":{"en":-6}}]}},
                    {"temperatures":{"temperature":[{"units":{"en":"F"},"value":{"en":50}}]}},
                    {"temperatures":{"temperature":[{"value":{"en":null}}]}}
                ]}
            }}]}
            """;
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var client = new HttpClient(new ResponseHandler(new Dictionary<string, string>
        {
            ["/collections/swob-realtime/items"] = current,
            ["/collections/citypageweather-realtime/items"] = forecast
        })) { BaseAddress = new Uri("https://api.weather.gc.ca/") };
        var provider = new EnvCanadaProvider(new TestHttpClientFactory(client), cache, TestBackOff.Create(cache), NullLogger<EnvCanadaProvider>.Instance);

        var observation = await provider.GetCurrentAsync(45.4215, -75.6972);
        var result = await provider.GetForecastAsync(45.4215, -75.6972);

        Assert.NotNull(observation);
        Assert.Equal(-4.5, observation.Temperature);
        Assert.NotNull(result);
        Assert.Equal(-6, result.Forecasts[0].Temperature);
        Assert.Equal(10, result.Forecasts[1].Temperature);
        Assert.Null(result.Forecasts[2].Temperature);
    }

    private static HttpClient CreateNwsClient(string observation, string forecast) =>
        new(new ResponseHandler(new Dictionary<string, string>
        {
            ["/points/40.7128,-74.0060"] = """
                {"properties":{"observationStations":"https://api.weather.gov/stations",
                "forecastHourly":"https://api.weather.gov/forecast"}}
                """,
            ["/stations"] = """{"features":[{"properties":{"stationIdentifier":"KNYC"}}]}""",
            ["/stations/KNYC/observations/latest"] = observation,
            ["/forecast"] = forecast
        })) { BaseAddress = new Uri("https://api.weather.gov/") };

    private sealed class TestHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class ResponseHandler(Dictionary<string, string> responses) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.AbsolutePath
                ?? throw new InvalidOperationException("Request has no URI.");
            if (!responses.TryGetValue(path, out var json))
                throw new InvalidOperationException($"Unexpected request: {request.RequestUri}");

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }
}
