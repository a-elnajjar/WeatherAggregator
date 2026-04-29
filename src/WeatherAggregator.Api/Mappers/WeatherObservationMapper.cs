using WeatherAggregator.DTOs;
using WeatherAggregator.Models;

namespace WeatherAggregator.Mappers;

internal static class WeatherObservationMapper
{
    internal static WeatherCurrentDto ToCurrentDto(this WeatherObservation obs) => new(
        obs.Source,
        obs.Location,
        obs.Temperature,
        obs.WindSpeed,
        obs.WindDirection,
        obs.Humidity,
        obs.Description,
        obs.ObservedAt
    );

    internal static WeatherForecastDto ToForecastDto(this WeatherObservation obs) => new(
        obs.Source,
        obs.Location,
        obs.Forecasts.Select(f => new ForecastPeriodDto(
            f.Name,
            f.Temperature,
            f.WindSpeed,
            f.WindDirection,
            f.Description
        )).ToArray()
    );
}
