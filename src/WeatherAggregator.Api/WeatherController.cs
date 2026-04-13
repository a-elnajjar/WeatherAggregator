using Microsoft.AspNetCore.Mvc;
using WeatherAggregator.DTOs;

namespace WeatherAggregator;

[ApiController]
[Route("api/weather")]
public class WeatherController : ControllerBase
{
    private readonly IWeatherService weather;

    public WeatherController(IWeatherService weather)
    {
        this.weather = weather;
    }

    [HttpGet("current")]
    public async Task<IActionResult> GetCurrent([FromQuery] double lat, [FromQuery] double lon)
    {
        if (!IsValidCoordinate(lat, lon))
            return BadRequest("Latitude must be between -90 and 90, longitude between -180 and 180");

        var result = await weather.GetCurrentAsync(lat, lon);
        if (result is null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Weather source unavailable");

        var dto = new WeatherCurrentDto(
            result.Source,
            result.Location,
            result.Temperature,
            result.WindSpeed,
            result.WindDirection,
            result.Humidity,
            result.Description,
            result.ObservedAt
        );

        return Ok(dto);
    }

    [HttpGet("forecast")]
    public async Task<IActionResult> GetForecast([FromQuery] double lat, [FromQuery] double lon)
    {
        if (!IsValidCoordinate(lat, lon))
            return BadRequest("Latitude must be between -90 and 90, longitude between -180 and 180");

        var result = await weather.GetCurrentAsync(lat, lon);
        if (result is null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Weather source unavailable");

        var dto = new WeatherForecastDto(
            result.Source,
            result.Location,
            result.Forecasts.Select(f => new ForecastPeriodDto(
                f.Name,
                f.Temperature,
                f.WindSpeed,
                f.WindDirection,
                f.Description
            )).ToArray()
        );

        return Ok(dto);
    }

    private static bool IsValidCoordinate(double lat, double lon)
        => lat >= -90 && lat <= 90 && lon >= -180 && lon <= 180;
}
