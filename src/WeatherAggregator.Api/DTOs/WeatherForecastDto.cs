namespace WeatherAggregator.DTOs;

public record ForecastPeriodDto(
    string Name,
    double? Temperature,
    double? WindSpeed,
    double? WindDirection,
    string? Description
);

public record WeatherForecastDto(
    string Source,
    string Location,
    IReadOnlyList<ForecastPeriodDto> Periods
);
