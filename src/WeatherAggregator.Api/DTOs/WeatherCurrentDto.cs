namespace WeatherAggregator.DTOs;

public record WeatherCurrentDto(
    string Source,
    string Location,
    double? Temperature,
    string? WindSpeed,
    string? WindDirection,
    double? Humidity,
    string? Description,
    DateTime ObservedAt
);
