namespace WeatherAggregator.DTOs;

public record ForecastPeriodDto(
    string Name,
    double? Temperature,
    string? WindSpeed,
    string? WindDirection,
    string? Description
);

public record WeatherForecastDto(
    string Source,
    string Location,
    IReadOnlyList<ForecastPeriodDto> Periods
);
