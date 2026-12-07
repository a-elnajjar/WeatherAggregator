using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using WeatherAggregator.Services;

namespace WeatherAggregator.Api.Tests;

public class WindSpeedNormalizationTests
{
    [Theory]
    [InlineData("5 mph", 8.0)]
    [InlineData("5 to 10 mph", 16.0)] // ranges use the upper value
    [InlineData("0 mph", 0.0)]
    [InlineData("", null)]
    public async Task NwsForecast_ConvertsMphTextToKmh(string upstream, double? expected)
    {
        var result = await RunAsync(
            """{"unitCode":"wmoUnit:km_h-1","value":10}""",
            upstream);

        Assert.Equal(expected, result.Forecasts[0].WindSpeed);
    }

    [Theory]
    [InlineData("wmoUnit:km_h-1", 12.5, 12.5)]
    [InlineData("wmoUnit:m_s-1", 5, 18.0)]
    [InlineData("wmoUnit:mi_h-1", 10, 16.1)]
    [InlineData("wmoUnit:kn", 10, 18.5)]
    public async Task NwsCurrent_ConvertsObservationUnitToKmh(string unit, double value, double expected)
    {
        var result = await RunAsync(
            $$"""{"unitCode":"{{unit}}","value":{{value}}}""",
            "5 mph");

        Assert.Equal(expected, result.WindSpeed);
    }

    [Fact]
    public async Task NwsForecast_ConvertsCompassToDegrees()
    {
        var result = await RunAsync("""{"unitCode":"wmoUnit:km_h-1","value":10}""", "5 mph");

        Assert.Equal(247.5, result.Forecasts[0].WindDirection);
    }

    [Fact]
    public async Task NwsCurrent_CalmWind_HasNoDirection()
    {
        var result = await RunAsync(
            """{"unitCode":"wmoUnit:km_h-1","value":0},"windDirection":{"unitCode":"wmoUnit:degree_(angle)","value":0}""",
            "5 mph");

        Assert.Equal(0, result.WindSpeed);
        Assert.Null(result.WindDirection);
    }

    private static async Task<WeatherAggregator.Models.WeatherObservation> RunAsync(string windJson, string forecastWind)
    {
        var observation = $$$"""
            {"properties":{"temperature":{"unitCode":"wmoUnit:degC","value":10},"windSpeed":{{{windJson}}}}}
            """;
        var forecast = $$$"""
            {"properties":{"periods":[{"name":"Now","temperature":50,"temperatureUnit":"F","windSpeed":"{{{forecastWind}}}","windDirection":"WSW"}]}}
            """;

        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var client = new HttpClient(new Handler(observation, forecast)) { BaseAddress = new Uri("https://api.weather.gov/") };
        var provider = new NwsProvider(new Factory(client), cache, TestBackOff.Create(cache), NullLogger<NwsProvider>.Instance);

        var result = await provider.GetCurrentAsync(40.7128, -74.0060);
        Assert.NotNull(result);
        return result;
    }

    private sealed class Factory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class Handler(string observation, string forecast) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var json = request.RequestUri?.AbsolutePath switch
            {
                "/points/40.7128,-74.0060" => """
                    {"properties":{"observationStations":"https://api.weather.gov/gridpoints/OKX/33,42/stations",
                    "forecastHourly":"https://api.weather.gov/gridpoints/OKX/33,42/forecast/hourly"}}
                    """,
                "/gridpoints/OKX/33,42/stations" => """{"features":[{"properties":{"stationIdentifier":"KNYC"}}]}""",
                "/stations/KNYC/observations/latest" => observation,
                "/gridpoints/OKX/33,42/forecast/hourly" => forecast,
                _ => throw new InvalidOperationException($"Unexpected NWS request: {request.RequestUri}")
            };

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/geo+json")
            });
        }
    }
}
