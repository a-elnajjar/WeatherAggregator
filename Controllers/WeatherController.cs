using Microsoft.AspNetCore.Mvc;
using WeatherAggregator.DTOs;

namespace WeatherAggregator;

[ApiController]
[Route("api/weather")]
public class WeatherController : ControllerBase
{
    private readonly IWeatherService _weather;

    public WeatherController(IWeatherService weather)
    {
        _weather = weather;
    }

    [HttpGet("current")]
    public async Task<IActionResult> GetCurrent([FromQuery] double lat, [FromQuery] double lon)
    {
        if (!IsValidCoordinate(lat, lon))
            return BadRequest("Latitude must be between -90 and 90, longitude between -180 and 180");

        var result = await _weather.GetCurrentAsync(lat, lon);
        

        var r = result;
        var dto = new WeatherCurrentDto(
            r.Source, r.Location, r.Temperature, r.WindSpeed,
            r.WindDirection, r.Humidity, r.Description, r.ObservedAt
        );

        return Ok(dto);
    }

    [HttpGet("forecast")]
    public async Task<IActionResult> GetForecast([FromQuery] double lat, [FromQuery] double lon)
    {
        if (!IsValidCoordinate(lat, lon))
            return BadRequest("Latitude must be between -90 and 90, longitude between -180 and 180");

        var result = await _weather.GetCurrentAsync(lat, lon);
        if (result == null) return NotFound("No forecast data available for the given coordinates");

        var dto = new WeatherForecastDto(
            result.Source,
            result.Location,
            result.Forecasts.Select(f => new ForecastPeriodDto(
                f.Name, f.Temperature, f.WindSpeed, f.WindDirection, f.Description
            )).ToArray()
        );

        return Ok(dto);
    }

    private static bool IsValidCoordinate(double lat, double lon)
        => lat >= -90 && lat <= 90 && lon >= -180 && lon <= 180;
}
