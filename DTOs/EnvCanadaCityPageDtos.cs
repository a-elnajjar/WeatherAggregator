namespace WeatherAggregator.DTOs.External;

internal class EnvCanadaCityPageResponse
{
    public List<EnvCanadaCityPageFeature> Features { get; set; } = default!;
}

internal class EnvCanadaCityPageFeature
{
    public EnvCanadaCityPageProperties Properties { get; set; } = default!;
}

internal class EnvCanadaCityPageProperties
{
    public EnvCanadaBilingualString? Name { get; set; }
    public EnvCanadaForecastGroup? ForecastGroup { get; set; }
}

internal class EnvCanadaBilingualString
{
    public string? En { get; set; }
}

internal class EnvCanadaBilingualDouble
{
    public double? En { get; set; }
}

internal class EnvCanadaForecastGroup
{
    public List<EnvCanadaForecastPeriod>? Forecasts { get; set; }
}

internal class EnvCanadaForecastPeriod
{
    public EnvCanadaPeriodName? Period { get; set; }
    public EnvCanadaTemperatures? Temperatures { get; set; }
    public EnvCanadaBilingualString? CloudPrecip { get; set; }
}

internal class EnvCanadaPeriodName
{
    public EnvCanadaBilingualString? TextForecastName { get; set; }
}

internal class EnvCanadaTemperatures
{
    public List<EnvCanadaTemperatureEntry>? Temperature { get; set; }
}

internal class EnvCanadaTemperatureEntry
{
    public EnvCanadaBilingualDouble? Value { get; set; }
}
