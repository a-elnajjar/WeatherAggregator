using System.Text.Json.Serialization;

namespace WeatherAggregator.DTOs.External;

// EC Canada GeoMet SWOB realtime observation
// API: https://api.weather.gc.ca/collections/swob-realtime/items
internal class EcObservationCollection
{
    public List<EcObservationFeature> Features { get; set; } = new();
}

internal class EcObservationFeature
{
    public EcObservationProperties Properties { get; set; } = new();
}

internal class EcObservationProperties
{
    [JsonPropertyName("station_name")]
    public string? StationName { get; set; }

    [JsonPropertyName("air_temperature|value")]
    public double? Temperature { get; set; }

    [JsonPropertyName("wind_speed|value")]
    public double? WindSpeed { get; set; }

    [JsonPropertyName("wind_direction|value")]
    public double? WindDirection { get; set; }

    [JsonPropertyName("relative_humidity|value")]
    public double? RelativeHumidity { get; set; }

    [JsonPropertyName("present_weather|value")]
    public string? PresentWeather { get; set; }

    [JsonPropertyName("date_tm|value")]
    public string? ObservationTime { get; set; }
}

// EC Canada GeoMet forecast
// API: https://api.weather.gc.ca/collections/forecasts-regionaux/items
internal class EcForecastCollection
{
    public List<EcForecastFeature> Features { get; set; } = new();
}

internal class EcForecastFeature
{
    public EcForecastProperties Properties { get; set; } = new();
}

internal class EcForecastProperties
{
    [JsonPropertyName("period_name")]
    public string? PeriodName { get; set; }

    [JsonPropertyName("temperature")]
    public double? Temperature { get; set; }

    [JsonPropertyName("wind_speed")]
    public string? WindSpeed { get; set; }

    [JsonPropertyName("wind_direction")]
    public string? WindDirection { get; set; }

    [JsonPropertyName("summary")]
    public string? Summary { get; set; }
}
