using Microsoft.AspNetCore.Mvc;
using WeatherAggregator.Services;
using Asp.Versioning;
using Microsoft.AspNetCore.RateLimiting;
using WeatherAggregator.Versioning;

namespace WeatherAggregator.Controllers;

[ApiController]
[ApiVersion(ApiVersions.V1_5)]
[EnableRateLimiting("weather")]
[Route("api/v{version:apiVersion}/weather")]
public class WeatherController : ControllerBase
{
    private readonly IWeatherService weather;

    public WeatherController(IWeatherService weather)
    {
        this.weather = weather;
    }

    [HttpGet("current")]
    public async Task<IActionResult> GetCurrent([FromQuery] string country, [FromQuery] double lat, [FromQuery] double lon)
    {
        if (string.IsNullOrWhiteSpace(country))
            return BadRequest("Country code is required");
        if (!IsValidCoordinate(lat, lon))
            return BadRequest("Latitude must be between -90 and 90, longitude between -180 and 180");

        var result = await weather.GetCurrentAsync(country, lat, lon);
        if (result is null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Weather source unavailable");

        return Ok(result);
    }

    [HttpGet("forecast")]
    public async Task<IActionResult> GetForecast([FromQuery] string country, [FromQuery] double lat, [FromQuery] double lon)
    {
        if (string.IsNullOrWhiteSpace(country))
            return BadRequest("Country code is required");
        if (!IsValidCoordinate(lat, lon))
            return BadRequest("Latitude must be between -90 and 90, longitude between -180 and 180");

        var result = await weather.GetForecastAsync(country, lat, lon);
        if (result is null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Weather source unavailable");


        return Ok(result);
    }

    private static bool IsValidCoordinate(double lat, double lon)
        => lat >= -90 && lat <= 90 && lon >= -180 && lon <= 180;
}
