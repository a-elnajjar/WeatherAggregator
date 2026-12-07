# Quickstart: Validate Fast Responses During a Source Outage

Run these from the repository root. Each step states the expected outcome.

## Prerequisites

- .NET SDK 10
- Network access to `api.weather.gov` and `api.weather.gc.ca`, for the healthy-path checks
- Feature 001 implemented on branch `001-outage-fast-fail`

## 1. Build and run the automated tests

```bash
dotnet build
dotnet test WeatherAggregator.sln
```

**Expected**: build succeeds. All existing tests pass, and the new `UpstreamBackOffTests` and `ProviderBackOffTests` pass. Covered behaviors: cooldown doubles from 30 s to the 5 min cap; success clears the record; a timeout counts as a failure; a cooling location makes no upstream call; a cached result is served during cooldown.

## 2. Start the API

```bash
dotnet run --project src/WeatherAggregator.Api --launch-profile http
```

**Expected**: the API listens on `http://localhost:5171`. Startup fails with a clear message if an `UpstreamBackOff` value is invalid (for example, a zero timeout).

## 3. Confirm healthy responses are unchanged (SC-004)

```bash
curl -s "http://localhost:5171/api/v1/weather/current?country=us&lat=40.71&lon=-74.01" -i
curl -s "http://localhost:5171/api/v1/weather/current?country=ca&lat=43.6532&lon=-79.3832" -i
```

**Expected**: HTTP 200 with the same JSON shape as before. No `Retry-After` header.

## 4. Simulate an outage

Turn off the network connection (or block `api.weather.gov` at the firewall). Use a location that has no cached result, so the request reaches the source.

```bash
time curl -s "http://localhost:5171/api/v1/weather/current?country=us&lat=41.00&lon=-73.00" -i
```

**Expected**: 503 `"Weather source unavailable"` after about 10 s, not 100 s. The log shows a cooldown start for `weather.gov` at that location, with 30 s.

## 5. Confirm the cooldown (SC-001, SC-002)

Repeat the same request immediately:

```bash
time curl -s "http://localhost:5171/api/v1/weather/current?country=us&lat=41.00&lon=-73.00" -i
```

**Expected**: 503 in under 1 s, with `Retry-After` set to about 30 minus the elapsed time, rounded up. The log shows a cooldown skip, and no outbound request is made.

Send about 100 concurrent requests for the same location (for example with `xargs -P 100`). **Expected**: at most 3 upstream lookups during the first cooldown window (check the logs), and every response is 503.

## 6. Confirm cached results are still served (FR-006)

With the network still off, request a location that was fetched successfully within the last 10 minutes.

**Expected**: 200 with the cached data.

## 7. Confirm recovery

Restore the network. Wait for the cooldown to end (30 s after the first failure), then request the location again.

**Expected**: 200 with live data. The log shows a cooldown clear for that source and location. A later request has no `Retry-After` header.

## 8. Confirm configuration without code changes (FR-008)

Stop the API. Restart it with a shorter cooldown cap:

```bash
UpstreamBackOff__CooldownMaxSeconds=60 dotnet run --project src/WeatherAggregator.Api --launch-profile http
```

**Expected**: repeated outage failures cap at a 60 s cooldown.

## Troubleshooting

- **A healthy location returns 503**: check the logs for an upstream error. A null result from the source also counts as a failure, so the source may have returned no data.
- **Startup fails**: an `UpstreamBackOff` value is invalid. The error names the setting.
- **Cooldown seems to last longer than expected**: each consecutive failure doubles it, up to the cap. Failures also reset after 5 minutes without any.
