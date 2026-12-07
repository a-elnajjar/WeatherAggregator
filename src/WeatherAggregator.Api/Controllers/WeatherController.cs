using Microsoft.AspNetCore.Mvc;
using WeatherAggregator.Services;
using Asp.Versioning;
using Microsoft.AspNetCore.RateLimiting;
using WeatherAggregator.Versioning;

namespace WeatherAggregator.Controllers;

[ApiController]
[ApiVersion(ApiVersions.V1)]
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

        try
        {
            var result = await weather.GetCurrentAsync(country, lat, lon);
            if (result is null)
                return UnavailableResponse();

            return Ok(result);
        }
        catch (SourceCoolingDownException ex)
        {
            return CoolingDownResponse(ex);
        }
    }

    [HttpGet("forecast")]
    public async Task<IActionResult> GetForecast([FromQuery] string country, [FromQuery] double lat, [FromQuery] double lon)
    {
        if (string.IsNullOrWhiteSpace(country))
            return BadRequest("Country code is required");
        if (!IsValidCoordinate(lat, lon))
            return BadRequest("Latitude must be between -90 and 90, longitude between -180 and 180");

        try
        {
            var result = await weather.GetForecastAsync(country, lat, lon);
            if (result is null)
                return UnavailableResponse();

            return Ok(result);
        }
        catch (SourceCoolingDownException ex)
        {
            return CoolingDownResponse(ex);
        }
    }

    private IActionResult UnavailableResponse() =>
        StatusCode(StatusCodes.Status503ServiceUnavailable, "Weather source unavailable");

    // Same 503 body as before, plus Retry-After (contracts/weather-api-v1.md): whole seconds, rounded up, at least 1.
    private IActionResult CoolingDownResponse(SourceCoolingDownException ex)
    {
        Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(ex.RemainingSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return UnavailableResponse();
    }

    private static bool IsValidCoordinate(double lat, double lon)
        => lat >= -90 && lat <= 90 && lon >= -180 && lon <= 180;
}
