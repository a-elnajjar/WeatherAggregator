# AGENTS.md

Guidance for coding agents working in this repository. The project constitution
(`.specify/memory/constitution.md`) takes precedence where the two conflict.

## Commands

.NET SDK 10. The repository root has both `WeatherAggregator.sln` and an empty
`WeatherAggregator.slnx`, so `dotnet build` and `dotnet test` need the solution named.

```bash
# Run the API
dotnet run --project src/WeatherAggregator.Api --launch-profile http

# Build
dotnet build WeatherAggregator.sln

# Run tests
dotnet test WeatherAggregator.sln

# Run a single test class
dotnet test WeatherAggregator.sln --filter "FullyQualifiedName~ClassName"

# Docker
docker build -t weather-aggregator .
docker run -p 8080:8080 weather-aggregator
```

Code lives in `src/WeatherAggregator.Api`, tests in `tests/WeatherAggregator.Api.Tests`.

## Architecture

```
WeatherController
    └── IWeatherService (WeatherService)
            ├── INwsProvider (NwsProvider)             — country "us"/"usa"
            └── IEnvCanadaProvider (EnvCanadaProvider) — country "ca"/"canada"
```

`WeatherService` routes on `country` (case-insensitive). Providers return the internal `WeatherObservation`
model, and `Mappers/WeatherObservationMapper.cs` converts it into public DTOs.

Providers are singletons. Each has its own `SemaphoreSlim(1,1)` and uses double-checked
locking: check cache → check back-off → acquire lock → check both again → fetch →
write cache (10-minute TTL in `IMemoryCache`).

**NWS** (`weather.gov`):
1. `points/{lat},{lon}` → forecast zone, station list and hourly forecast URLs
2. `{forecastZone}/observations` → pick the most complete station, then the nearest
3. If the zone has no usable data, query the latest observation of up to 5 listed stations
4. Fetch the hourly forecast (first 6 periods)

Current and forecast share one cached result, so `GetForecastAsync` calls `GetCurrentAsync`.

**Environment Canada** (`weather.gc.ca`), cached separately:
- Current: `collections/swob-realtime/items`
- Forecast: `collections/citypageweather-realtime/items` (first 6 periods)

## Upstream back-off

`Services/UpstreamBackOff.cs` holds two kinds of state. Both surface as
`SourceCoolingDownException`, which the controller turns into `503` with `Retry-After`.

- **Location cooldown**: a failed, timed-out or empty lookup pauses that source for that
  location, doubling with each consecutive failure.
- **Source pause**: `ThrottleSignalHandler` sees HTTP 429, or 503 with `Retry-After`, and
  pauses the whole source for all locations.

Cached results are still served in both cases. Limits are in the `UpstreamBackOff` section
of `appsettings.json` (`CallTimeoutSeconds`, `CooldownStartSeconds`, `CooldownMaxSeconds`).

When changing this code:
- Use `Microsoft.Extensions.Http.Resilience` for HTTP resilience. The pipeline is
  timeout-only today; retries and recovery are separate features (`specs/003`, `specs/004`).
- Providers must record lookup failures with `RecordLookupFailure`, so a source pause
  does not also create a location cooldown.
- `WeatherService` must keep rethrowing `SourceCoolingDownException`.
- Use the injected `TimeProvider` for time; tests drive it with `ManualTimeProvider`.

## Data rules

- Temperatures are returned in Celsius. A missing or unsupported unit fails the request.
- Wind speed is returned in km/h, wind direction in degrees.
- Unavailable values stay `null`. Never fill them from another station.
- External DTOs (`DTOs/External/`) are `internal` and stay in the provider layer.

## API

Base URL: `http://localhost:5171`. Swagger UI is at `/swagger` in Development.

- `GET /api/v1/weather/current?country=us&lat=40.71&lon=-74.01`
- `GET /api/v1/weather/forecast?country=us&lat=40.71&lon=-74.01`

| Status | When |
|---|---|
| `400` | Missing country, or coordinates out of range |
| `429` | Inbound rate limit exceeded (100 per minute, queue of 50) |
| `503` | Unsupported country or unavailable source |

`UseHttpsRedirection` is enabled outside Development only.

## Workflow

- Features are specified under `specs/` using Spec Kit.
- Changes to endpoints, status codes or data-source rules must update `README.md`.
