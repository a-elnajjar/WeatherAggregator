using System.Text.Json.Serialization;

namespace WeatherAggregator.DTOs.External;

internal class EnvCanadaFeatureCollection
{
    public List<EnvCanadaFeature> Features { get; set; } = default!;
}

internal class EnvCanadaFeature
{
    public EnvCanadaProperties Properties { get; set; } = default!;
}

internal class EnvCanadaProperties
{
    [JsonPropertyName("stn_nam-value")]
    public string? StnNam { get; set; }

    [JsonPropertyName("air_temp")]
    public double? AirTemp { get; set; }

    [JsonPropertyName("avg_wnd_spd_10m_pst1mt")]
    public double? WindSpeed { get; set; }

    [JsonPropertyName("avg_wnd_dir_10m_pst1mt")]
    public double? WindDirection { get; set; }

    [JsonPropertyName("rel_hum")]
    public double? RelativeHumidity { get; set; }
}
