# WeatherAggregator

Simple ASP.NET Core API that aggregates weather data by coordinates.

## Prerequisites

- .NET SDK 10
- macOS (for iOS Simulator steps)

## Run Locally

From the project root:

```bash
dotnet run --launch-profile https
```

Expected listeners:

- https://localhost:7238
- http://localhost:5046

## API Endpoints

### Current Weather

```http
GET /api/weather/current?lat={latitude}&lon={longitude}
```

Example:

```bash
curl -k "https://localhost:7238/api/weather/current?lat=40.7128&lon=-74.006"
```

### Forecast

```http
GET /api/weather/forecast?lat={latitude}&lon={longitude}
```

Example:

```bash
curl -k "https://localhost:7238/api/weather/forecast?lat=37.33233141&lon=-122.0312186"
```

## Test Coordinates

### Canada

- Ottawa: lat=45.4215, lon=-75.6972
- Toronto: lat=43.6532, lon=-79.3832
- Vancouver: lat=49.2827, lon=-123.1207

### United States

- New York: lat=40.7128, lon=-74.0060
- Los Angeles: lat=34.0522, lon=-118.2437
- San Jose: lat=37.33233141, lon=-122.0312186

