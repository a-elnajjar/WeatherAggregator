# WeatherAggregator

Simple ASP.NET Core API that aggregates weather data by coordinates.

## Prerequisites

- .NET SDK 10
- macOS (for iOS Simulator steps)

## Run Locally

From the project root:

```bash
dotnet run --project src/WeatherAggregator.Api --launch-profile http
```

Expected listeners:

- http://localhost:5171
- https://localhost:7171 (https profile)

## API Endpoints

All endpoints are versioned under `/api/v1/`.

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
curl "http://localhost:5171/api/weather/current?country=ca&lat=43.65&lon=-79.38"
curl "http://localhost:5171/api/weather/current?country=us&lat=40.71&lon=-74.01"
```

### Forecast

```http
GET /api/v1/weather/forecast?country={country}&lat={latitude}&lon={longitude}
```

Examples:

```bash
curl "http://localhost:5171/api/weather/forecast?country=ca&lat=43.65&lon=-79.38"
curl "http://localhost:5171/api/weather/forecast?country=us&lat=40.71&lon=-74.01"
```

### API Versioning

The version can also be specified via:

- **Query string:** `?api-version=1.0`
- **Header:** `X-Api-Version: 1.0`

## Test Coordinates

### Canada code "ca" upper or lower case works with the API, here are some coordinates for testing:

- Ottawa: lat=45.4215, lon=-75.6972
- Toronto: lat=43.6532, lon=-79.3832
- Vancouver: lat=49.2827, lon=-123.1207

### United States code "us" upper or lower case works  with the API, but here are some coordinates for testing:

- New York: lat=40.7128, lon=-74.0060
- Los Angeles: lat=34.0522, lon=-118.2437
- San Jose: lat=37.33233141, lon=-122.0312186

## To-Do

### 1. Investigate missing US observations

- [ ] Compare the raw weather.gov response with the backend's output.
- [ ] Check parsing of temperature, humidity, and wind fields.
- [ ] Keep genuinely unavailable values as `null`.

### 2. Verify temperature units

- [ ] Confirm units separately for current weather and forecasts from each provider.
- [ ] Don't assume all responses are Celsius.

### 3. Normalize temperatures in the backend

- [ ] Convert Fahrenheit to Celsius where needed: `(°F − 32) × 5 / 9`.
- [ ] Add an explicit `"temperatureUnit": "C"` field.
- [ ] Apply this consistently to US and Canadian responses.
