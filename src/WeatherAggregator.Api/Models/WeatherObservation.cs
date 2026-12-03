namespace WeatherAggregator.Models;

public record WeatherObservation(
    string Source,
    string Location,
    double? Temperature,
    double? WindSpeed,
    double? WindDirection,
    double? Humidity,
    string? Description,
    DateTime ObservedAt,
    List<ForecastPeriod> Forecasts
);

public record ForecastPeriod(
    string Name,
    double? Temperature,
    double? WindSpeed,
    double? WindDirection,
    string? Description
);
