# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

```bash
# Run the API (http only, no redirect loop)
dotnet run --project src/WeatherAggregator.Api --launch-profile http

# Run tests
dotnet test

# Run a single test class
dotnet test --filter "FullyQualifiedName~ClassName"

# Build
dotnet build

# Docker
docker build -t weather-aggregator .
docker run -p 8080:8080 weather-aggregator
```

The active project is `src/WeatherAggregator.Api`. The root-level `WeatherAggregator.csproj` / `Controllers/` / `Services/` files are an older copy and are not part of the solution — the solution file (`WeatherAggregator.sln`) references only the `src/` and `tests/` projects.

## Architecture

Request flow:

```
WeatherController
    └── IWeatherService (WeatherService)
            ├── INwsProvider  (NwsProvider)   — country "us"/"usa"
            └── IEnvCanadaProvider (EnvCanadaProvider) — country "ca"/"canada"
```

`WeatherService` acts as a router: it switches on the `country` parameter and delegates to the appropriate provider. Both providers return a `WeatherObservation` (the internal domain model), which `WeatherService` maps manually into `WeatherCurrentDto` or `WeatherForecastDto` before returning to the controller. There are `//TODO` comments marking where a proper mapper should go.

**Providers** (`NwsProvider`, `EnvCanadaProvider`) are registered as **singletons** and share a `SemaphoreSlim(1,1)` to prevent thundering-herd on cache misses. They use a double-checked locking pattern: check cache → acquire lock → check cache again → fetch from upstream → write cache (10-minute TTL via `IMemoryCache`).

**NWS flow** (3 chained API calls):
1. `points/{lat},{lon}` → resolves observation station URL + hourly forecast URL
2. Fetch nearest station ID from the stations list
3. Fetch latest observation + hourly forecast (first 6 periods)

**EC Canada flow** (single API call):
- `swob-realtime/items?bbox=...` — returns real-time surface weather observations
- No forecast data is returned by EC Canada currently (`Forecasts: []` in `WeatherObservation`)

## Key Types

| Type | Location | Role |
|---|---|---|
| `WeatherObservation` | `Models/` | Internal domain record shared by both providers |
| `ForecastPeriod` | `Models/` | Single forecast slot inside `WeatherObservation` |
| `WeatherCurrentDto` | `DTOs/` | Public API response for current weather |
| `WeatherForecastDto` / `ForecastPeriodDto` | `DTOs/` | Public API response for forecast |
| `NwsDtos` | `DTOs/External/` | Typed wrappers for weather.gov GeoJSON responses |
| `EcCanadaDtos` | `DTOs/External/` | Typed wrappers for api.weather.gc.ca SWOB responses |

External DTO classes are `internal` — they never leave the provider layer.

## API

Base URL: `http://localhost:5171` (http profile) or `https://localhost:7171` (https profile).

- `GET /api/v1/weather/current?country=us&lat=40.71&lon=-74.01`
- `GET /api/v1/weather/forecast?country=us&lat=40.71&lon=-74.01`

Accepted country values: `us`, `usa`, `ca`, `canada` (case-insensitive). Any other value returns `null` from the service, which the controller maps to `503`.

Version can also be passed via `?api-version=1.0` or `X-Api-Version: 1.0` header.

Use `-k` with `https://` locally to skip self-signed cert validation. Prefer `--launch-profile http` during development to avoid the `UseHttpsRedirection` 307 loop.

## Provider notes

- **NWS** fetches current observation and 6-period forecast in the same set of API calls, so `GetForecastAsync` reuses `GetCurrentAsync` (the result is cached).
- **EC Canada** uses two separate endpoints: `swob-realtime/items` for current and `forecasts-regionaux/items` for forecast, each cached independently.
- Mapping from `WeatherObservation` to DTOs lives in `Mappers/WeatherObservationMapper.cs` as extension methods.
