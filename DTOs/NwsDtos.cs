namespace WeatherAggregator.DTOs.External;

internal class NwsPointResponse
{
    public NwsPointProperties Properties { get; set; } = default!;
}

internal class NwsPointProperties
{
    public string ObservationStations { get; set; } = default!;
    public string ForecastHourly { get; set; } = default!;
}

internal class NwsStationsResponse
{
    public List<NwsStationFeature> Features { get; set; } = default!;
}

internal class NwsStationFeature
{
    public NwsStationProperties Properties { get; set; } = default!;
}

internal class NwsStationProperties
{
    public string StationIdentifier { get; set; } = default!;
}

internal class NwsObservationResponse
{
    public NwsObservationProperties Properties { get; set; } = default!;
}

internal class NwsObservationProperties
{
    public NwsQuantitativeValue? Temperature { get; set; }
    public NwsQuantitativeValue? WindSpeed { get; set; }
    public NwsQuantitativeValue? WindDirection { get; set; }
    public NwsQuantitativeValue? RelativeHumidity { get; set; }
    public string? TextDescription { get; set; }
}

internal class NwsQuantitativeValue
{
    public double? Value { get; set; }
}

internal class NwsForecastResponse
{
    public NwsForecastProperties Properties { get; set; } = default!;
}

internal class NwsForecastProperties
{
    public List<NwsForecastPeriod> Periods { get; set; } = default!;
}

internal class NwsForecastPeriod
{
    public string? Name { get; set; }
    public double? Temperature { get; set; }
    public string? WindSpeed { get; set; }
    public string? WindDirection { get; set; }
    public string? ShortForecast { get; set; }
}
