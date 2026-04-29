using Microsoft.AspNetCore.Mvc;
using WeatherAggregator.DTOs;
using Asp.Versioning;
using Microsoft.AspNetCore.RateLimiting;

namespace WeatherAggregator;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/weather")]
[EnableRateLimiting("weather")]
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
    public async Task<IActionResult> GetForecast([FromQuery] string country, [FromQuery] double lat, [FromQuery] double lon)
    {
        if (string.IsNullOrWhiteSpace(country))
            return BadRequest("country is required (e.g. ca, us)");
        if (!IsValidCoordinate(lat, lon))
            return BadRequest("Latitude must be between -90 and 90, longitude between -180 and 180");

        var result = await _weather.GetForecastAsync(country, lat, lon);
        if (result == null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Weather source unavailable for the given country");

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
