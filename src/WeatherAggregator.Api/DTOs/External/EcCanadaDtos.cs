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
    public EcPointGeometry? Geometry { get; set; }
    public EcObservationProperties Properties { get; set; } = new();
}

// GeoJSON point: coordinates are [lon, lat, (elevation)]
internal class EcPointGeometry
{
    public List<double> Coordinates { get; set; } = new();
}

internal class EcObservationProperties
{
    [JsonPropertyName("stn_nam-value")]
    public string? StationName { get; set; }

    [JsonPropertyName("air_temp")]
    public double? Temperature { get; set; }

    [JsonPropertyName("air_temp-uom")]
    public string? TemperatureUnit { get; set; }

    [JsonPropertyName("avg_wnd_spd_10m_pst10mts")]
    public double? WindSpeed { get; set; }

    [JsonPropertyName("avg_wnd_dir_10m_pst10mts")]
    public double? WindDirection { get; set; }

    [JsonPropertyName("rel_hum")]
    public double? RelativeHumidity { get; set; }

    [JsonPropertyName("present_weather")]
    public string? PresentWeather { get; set; }

    [JsonPropertyName("date_tm-value")]
    public string? ObservationTime { get; set; }
}

// EC Canada GeoMet City Page Weather (forecast)
// API: https://api.weather.gc.ca/collections/citypageweather-realtime/items
// Most values are bilingual objects: { "en": ..., "fr": ... }
internal class EcLocalized<T>
{
    public T? En { get; set; }
}

internal class EcLocalizedValue<T>
{
    public EcLocalized<T>? Value { get; set; }
    public EcLocalized<string>? Units { get; set; }
}

internal class EcCityPageCollection
{
    public List<EcCityPageFeature> Features { get; set; } = new();
}

internal class EcCityPageFeature
{
    public EcPointGeometry? Geometry { get; set; }
    public EcCityPageProperties Properties { get; set; } = new();
}

internal class EcCityPageProperties
{
    public EcLocalized<string>? Name { get; set; }
    public EcForecastGroup? ForecastGroup { get; set; }
}

internal class EcForecastGroup
{
    public List<EcForecast> Forecasts { get; set; } = new();
}

internal class EcForecast
{
    public EcForecastPeriodInfo? Period { get; set; }
    public EcForecastTemperatures? Temperatures { get; set; }
    public EcForecastWinds? Winds { get; set; }
    public EcLocalized<string>? TextSummary { get; set; }
}

internal class EcForecastPeriodInfo
{
    public EcLocalized<string>? TextForecastName { get; set; }
}

internal class EcForecastTemperatures
{
    public List<EcLocalizedValue<double?>> Temperature { get; set; } = new();
}

internal class EcForecastWinds
{
    public List<EcForecastWindPeriod> Periods { get; set; } = new();
}

internal class EcForecastWindPeriod
{
    public EcLocalizedValue<double?>? Speed { get; set; }
    public EcLocalized<string>? Direction { get; set; }
}
