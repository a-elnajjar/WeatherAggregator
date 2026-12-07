using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using WeatherAggregator.Services;

namespace WeatherAggregator.Api.Tests;

public class NwsStationSelectionTests
{
    private const double Lat = 40.7128, Lon = -74.0060;

    [Fact]
    public async Task Zone_PrefersCompleteReportOverNearerIncompleteStation()
    {
        // KLGA is nearer but its newest report lacks a description; KEWR is complete.
        const string zone = """
            {"features":[
              {"geometry":{"coordinates":[-73.88,40.78]},"properties":{"stationId":"KLGA","timestamp":"2026-12-03T04:05:00+00:00",
                "temperature":{"unitCode":"wmoUnit:degC","value":8},"relativeHumidity":{"value":70},"windSpeed":{"unitCode":"wmoUnit:km_h-1","value":9},"windDirection":{"value":200},"textDescription":""}},
              {"geometry":{"coordinates":[-74.17,40.70]},"properties":{"stationId":"KEWR","timestamp":"2026-12-03T04:05:00+00:00",
                "temperature":{"unitCode":"wmoUnit:degC","value":5},"relativeHumidity":{"value":81},"windSpeed":{"unitCode":"wmoUnit:km_h-1","value":9},"windDirection":{"value":210},"textDescription":"Clear"}}
            ]}
            """;

        var result = await RunAsync(zone);

        Assert.Equal("KEWR", result.Location);
        Assert.Equal(new DateTime(2026, 12, 3, 4, 5, 0, DateTimeKind.Utc), result.ObservedAt);
    }

    [Fact]
    public async Task Zone_PicksMostCompleteReportPerStation_AndNearestOnTie()
    {
        // KLGA's newest report is incomplete, but an older one within 2h is complete -> KLGA (nearest) wins on tie.
        const string zone = """
            {"features":[
              {"geometry":{"coordinates":[-73.88,40.78]},"properties":{"stationId":"KLGA","timestamp":"2026-12-03T04:05:00+00:00",
                "temperature":{"unitCode":"wmoUnit:degC","value":8},"relativeHumidity":{"value":70},"windSpeed":{"unitCode":"wmoUnit:km_h-1","value":9},"windDirection":{"value":200},"textDescription":""}},
              {"geometry":{"coordinates":[-74.17,40.70]},"properties":{"stationId":"KEWR","timestamp":"2026-12-03T04:05:00+00:00",
                "temperature":{"unitCode":"wmoUnit:degC","value":5},"relativeHumidity":{"value":81},"windSpeed":{"unitCode":"wmoUnit:km_h-1","value":9},"windDirection":{"value":210},"textDescription":"Clear"}},
              {"geometry":{"coordinates":[-73.88,40.78]},"properties":{"stationId":"KLGA","timestamp":"2026-12-03T03:51:00+00:00",
                "temperature":{"unitCode":"wmoUnit:degC","value":7.8},"relativeHumidity":{"value":73},"windSpeed":{"unitCode":"wmoUnit:km_h-1","value":9},"windDirection":{"value":200},"textDescription":"Mostly Clear"}}
            ]}
            """;

        var result = await RunAsync(zone);

        Assert.Equal("KLGA", result.Location);
        Assert.Equal(7.8, result.Temperature);
        Assert.Equal("Mostly Clear", result.Description);
    }

    [Fact]
    public async Task Zone_PrefersHourlyMetarOverNewerFiveMinuteReading()
    {
        // KTEB's newest 5-minute reading is a momentary calm; its hourly METAR 14 min earlier is the one to use.
        const string zone = """
            {"features":[
              {"geometry":{"coordinates":[-74.06,40.85]},"properties":{"stationId":"KTEB","timestamp":"2026-12-03T04:05:00+00:00",
                "temperature":{"unitCode":"wmoUnit:degC","value":4},"relativeHumidity":{"value":86},"windSpeed":{"unitCode":"wmoUnit:km_h-1","value":0},"windDirection":{"value":0},"textDescription":"Clear"}},
              {"geometry":{"coordinates":[-74.06,40.85]},"properties":{"stationId":"KTEB","timestamp":"2026-12-03T03:51:00+00:00",
                "rawMessage":"KTEB 030351Z 22003KT 10SM CLR 04/02 A3027",
                "temperature":{"unitCode":"wmoUnit:degC","value":4.4},"relativeHumidity":{"value":85},"windSpeed":{"unitCode":"wmoUnit:km_h-1","value":5.4},"windDirection":{"value":220},"textDescription":"Clear"}}
            ]}
            """;

        var result = await RunAsync(zone);

        Assert.Equal("KTEB", result.Location);
        Assert.Equal(5.4, result.WindSpeed);
        Assert.Equal(220, result.WindDirection);
        Assert.Equal(new DateTime(2026, 12, 3, 3, 51, 0, DateTimeKind.Utc), result.ObservedAt);
    }

    [Fact]
    public async Task EmptyZone_FallsBackToStationList()
    {
        var result = await RunAsync("""{"features":[]}""");

        Assert.Equal("KNYC", result.Location);
        Assert.Equal("Fallback", result.Description);
    }

    private static async Task<WeatherAggregator.Models.WeatherObservation> RunAsync(string zoneJson)
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var client = new HttpClient(new Handler(zoneJson)) { BaseAddress = new Uri("https://api.weather.gov/") };
        var provider = new NwsProvider(new Factory(client), cache, TestBackOff.Create(cache), NullLogger<NwsProvider>.Instance);

        var result = await provider.GetCurrentAsync(Lat, Lon);
        Assert.NotNull(result);
        return result;
    }

    private sealed class Factory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class Handler(string zoneJson) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var json = request.RequestUri?.AbsolutePath switch
            {
                "/points/40.7128,-74.0060" => """
                    {"properties":{"observationStations":"https://api.weather.gov/gridpoints/OKX/33,42/stations",
                    "forecastHourly":"https://api.weather.gov/gridpoints/OKX/33,42/forecast/hourly",
                    "forecastZone":"https://api.weather.gov/zones/forecast/NYZ072"}}
                    """,
                "/zones/forecast/NYZ072/observations" => zoneJson,
                "/gridpoints/OKX/33,42/stations" => """{"features":[{"properties":{"stationIdentifier":"KNYC"}}]}""",
                "/stations/KNYC/observations/latest" => """
                    {"properties":{"temperature":{"unitCode":"wmoUnit:degC","value":3},"textDescription":"Fallback"}}
                    """,
                "/gridpoints/OKX/33,42/forecast/hourly" => """
                    {"properties":{"periods":[{"name":"Now","temperature":40,"temperatureUnit":"F","shortForecast":"Clear"}]}}
                    """,
                _ => throw new InvalidOperationException($"Unexpected NWS request: {request.RequestUri}")
            };

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/geo+json")
            });
        }
    }
}
