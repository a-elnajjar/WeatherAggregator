namespace WeatherAggregator.Models;

public record WeatherObservation(
    string Source,
    string Location,
    double? Temperature,
    string? WindSpeed,
    string? WindDirection,
    double? Humidity,
    string? Description,
    DateTime ObservedAt,
    List<ForecastPeriod> Forecasts
);

public record ForecastPeriod(
    string Name,
    double? Temperature,
    string? WindSpeed,
    string? WindDirection,
    string? Description
);
