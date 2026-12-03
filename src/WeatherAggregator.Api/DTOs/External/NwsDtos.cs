namespace WeatherAggregator.DTOs.External;

internal class NwsPointResponse
{
    public NwsPointProperties Properties { get; set; } = new();
}

internal class NwsPointProperties
{
    public string ObservationStations { get; set; } = string.Empty;
    public string ForecastHourly { get; set; } = string.Empty;
    public string? ForecastZone { get; set; }
}

internal class NwsStationsResponse
{
    public List<NwsStationFeature> Features { get; set; } = new();
}

internal class NwsStationFeature
{
    public NwsStationProperties Properties { get; set; } = new();
}

internal class NwsStationProperties
{
    public string StationIdentifier { get; set; } = string.Empty;
}

internal class NwsObservationResponse
{
    public NwsObservationProperties Properties { get; set; } = new();
}

internal class NwsObservationCollection
{
    public List<NwsObservationFeature> Features { get; set; } = new();
}

internal class NwsObservationFeature
{
    public NwsPointGeometry? Geometry { get; set; }
    public NwsObservationProperties Properties { get; set; } = new();
}

internal class NwsPointGeometry
{
    // GeoJSON order: [lon, lat]
    public List<double> Coordinates { get; set; } = new();
}

internal class NwsObservationProperties
{
    public string? StationId { get; set; }
    public string? StationName { get; set; }
    public DateTimeOffset? Timestamp { get; set; }
    public string? RawMessage { get; set; }
    public NwsQuantitativeValue? Temperature { get; set; }
    public NwsQuantitativeValue? WindSpeed { get; set; }
    public NwsQuantitativeValue? WindDirection { get; set; }
    public NwsQuantitativeValue? RelativeHumidity { get; set; }
    public string? TextDescription { get; set; }
}

internal class NwsForecastResponse
{
    public NwsForecastProperties Properties { get; set; } = new();
}

internal class NwsForecastProperties
{
    public List<NwsForecastPeriod> Periods { get; set; } = new();
}

internal class NwsForecastPeriod
{
    public string? Name { get; set; }
    public double? Temperature { get; set; }
    public string? TemperatureUnit { get; set; }
    public string? WindSpeed { get; set; }
    public string? WindDirection { get; set; }
    public string? ShortForecast { get; set; }
}

internal class NwsQuantitativeValue
{
    public double? Value { get; set; }
    public string? UnitCode { get; set; }
}
