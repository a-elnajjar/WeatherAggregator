namespace WeatherAggregator.DTOs;

public record WeatherCurrentDto(
    string Source,
    string Location,
    double? Temperature,
    double? WindSpeed,
    double? WindDirection,
    double? Humidity,
    string? Description,
    DateTime ObservedAt
);
