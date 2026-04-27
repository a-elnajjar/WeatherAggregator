using Microsoft.AspNetCore.Mvc;
using WeatherAggregator.Services;

namespace WeatherAggregator.Controllers;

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
    public async Task<IActionResult> GetCurrent([FromQuery] string country, [FromQuery] double lat, [FromQuery] double lon)
    {
        if (string.IsNullOrWhiteSpace(country))
            return BadRequest("Country code is required");
        if (!string.Equals(country, "US", StringComparison.OrdinalIgnoreCase))
            return BadRequest("Only US locations are supported");
        if (!IsValidCoordinate(lat, lon))
            return BadRequest("Latitude must be between -90 and 90, longitude between -180 and 180");
            

        var result = await weather.GetCurrentAsync(lat, lon);
        if (result is null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Weather source unavailable");

        return Ok(result);
    }

    [HttpGet("forecast")]
    public async Task<IActionResult> GetForecast([FromQuery] string country, [FromQuery] double lat, [FromQuery] double lon)
    {
        if (string.IsNullOrWhiteSpace(country))
            return BadRequest("Country code is required");
        if (!string.Equals(country, "US", StringComparison.OrdinalIgnoreCase))
            return BadRequest("Only US locations are supported");
        if (!IsValidCoordinate(lat, lon))
            return BadRequest("Latitude must be between -90 and 90, longitude between -180 and 180");

        var result = await weather.GetForecastAsync(lat, lon);
        if (result is null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Weather source unavailable");


        return Ok(result);
    }

    private static bool IsValidCoordinate(double lat, double lon)
        => lat >= -90 && lat <= 90 && lon >= -180 && lon <= 180;
}
