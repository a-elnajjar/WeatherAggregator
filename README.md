# WeatherAggregator

Simple ASP.NET Core API that aggregates weather data by coordinates.

## Prerequisites

- .NET SDK 10

## Run Locally

From the project root:

```bash
dotnet run --project src/WeatherAggregator.Api --launch-profile http
```

Expected listeners:

- http://localhost:5171
- https://localhost:7171 (https profile)

## API Endpoints

The current API version is `1`; include it in the URL. Country codes `us`,
`usa`, `ca`, and `canada` are accepted case-insensitively.

### Swagger UI

```
http://localhost:5171/swagger
```

### Current Weather

```http
GET /api/v1/weather/current?country={country}&lat={latitude}&lon={longitude}
```

Examples:

```bash
curl "http://localhost:5171/api/v1/weather/current?country=ca&lat=43.65&lon=-79.38"
curl "http://localhost:5171/api/v1/weather/current?country=us&lat=40.71&lon=-74.01"
```

### Forecast

```http
GET /api/v1/weather/forecast?country={country}&lat={latitude}&lon={longitude}
```

Examples:

```bash
curl "http://localhost:5171/api/v1/weather/forecast?country=ca&lat=43.65&lon=-79.38"
curl "http://localhost:5171/api/v1/weather/forecast?country=us&lat=40.71&lon=-74.01"
```

### Errors

Missing country codes or out-of-range coordinates return HTTP 400. An
unsupported country or unavailable weather source returns HTTP 503.

When a weather source is failing or slow for a location, the API stops calling it
for that location for a cooldown period. Requests during the cooldown return HTTP 503
immediately, with a `Retry-After` header giving the number of seconds to wait (whole
seconds, at least 1). Cached results are still served during an outage.

When a source asks the API to slow down (HTTP 429, or HTTP 503 with `Retry-After`),
all calls to that source are paused for every location; the other source is not
affected. The pause lasts the stated wait, up to `CooldownMaxSeconds`. Without a
usable wait it starts at `CooldownStartSeconds` and doubles with each consecutive
pause. During a pause, cached results are still served and other requests get HTTP
503 with `Retry-After`.

### Upstream back-off settings

The limits live in the `UpstreamBackOff` section of `appsettings.json`. They can be
overridden without code changes, for example with `UpstreamBackOff__CooldownMaxSeconds=60`.

| Setting | Default | Meaning |
|---|---|---|
| `CallTimeoutSeconds` | 10 | Time limit for one upstream lookup (all calls for that lookup) |
| `CooldownStartSeconds` | 30 | Cooldown after the first failure; doubles with each consecutive failure |
| `CooldownMaxSeconds` | 300 | Upper limit for any cooldown. Must be at least `CooldownStartSeconds` |

Invalid values stop the application at startup with an error naming the setting.
A failure is a lookup that errors, exceeds the time limit, or returns no data. A
successful lookup clears the cooldown for that location.

## Test Coordinates

### Canada code "ca" upper or lower case works with the API, here are some coordinates for testing:

- Ottawa: lat=45.4215, lon=-75.6972
- Toronto: lat=43.6532, lon=-79.3832
- Vancouver: lat=49.2827, lon=-123.1207

### United States code "us" upper or lower case works  with the API, but here are some coordinates for testing:

- New York: lat=40.7128, lon=-74.0060
- Los Angeles: lat=34.0522, lon=-118.2437
- San Jose: lat=37.33233141, lon=-122.0312186

## Weather data sources

The two providers retrieve station observations differently:

### United States: weather.gov

1. The provider requests point information for the coordinates. This contains
   URLs for the station list and hourly forecast.
2. The station list contains station identifiers, not their current weather.
   The provider requests the latest observation for up to five stations, in
   the order returned, and selects the first reporting a temperature. If none
   reports one, it uses the first available observation.
3. It also fetches the hourly forecast and returns up to six periods. The
   current observation and forecast share one cached result.

The current response's `location` identifies the selected station. All current
measurements come from that station; missing values are not filled from others.
An upstream request failure can prevent the provider from checking later
stations.

### Canada: weather.gc.ca

The provider requests current observation records for a bounding box around
the coordinates, with up to 100 records sorted newest first. It selects a nearby
station reporting temperature, using the newest temperature-reporting record
per station among the returned records. If none reports temperature, it uses
the first returned record. The current response's `location` is the station name
when available.

Canadian forecasts come from a separate city forecast request. The provider
selects a nearby city with forecasts and returns up to six periods. Current
observations and forecasts are cached separately.

Both providers cache results for 10 minutes. Either source may omit individual
measurements; unavailable values remain `null`.

### Comparing a US observation

For example, the New York coordinates can resolve to station `KNYC`. Compare
the API's `location` and current-weather fields with the selected station's
raw observation:

```bash
curl "http://localhost:5171/api/v1/weather/current?country=us&lat=40.7128&lon=-74.0060"
curl -H "User-Agent: WeatherAggregator/1.0" "https://api.weather.gov/stations/KNYC/observations/latest"
```

Replace `KNYC` with the API's `location` if weather.gov selects another station.

## Temperature units

Current-weather and forecast temperatures are returned in degrees Celsius for
both providers. Fahrenheit values from upstream are converted using
`(°F - 32) × 5 / 9`; unavailable temperatures remain `null`. A temperature
with missing or unsupported upstream unit metadata causes the request to fail
rather than be reported in an unknown unit.

The response does not currently include a separate temperature-unit field.
Clients can convert Celsius for display according to user preferences:
`°F = (°C × 9 / 5) + 32`. Wind values are not normalized by this temperature
conversion.

## Tests

```bash
dotnet test WeatherAggregator.sln
```
