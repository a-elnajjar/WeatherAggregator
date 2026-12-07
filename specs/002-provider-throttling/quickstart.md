# Quickstart: Respect Weather Source Throttling

Use this guide to check the feature 002 behavior. Run the automated tests first. A live check is limited because weather.gov and weather.gc.ca cannot be made to throttle on demand.

## Prerequisites

- .NET SDK 10
- Repository root as the working directory
- Feature 001 is on `main` (its back-off code is the base for this feature)

## 1. Build and test

```bash
dotnet build WeatherAggregator.sln
dotnet test WeatherAggregator.sln
```

Expected: build succeeds; all tests pass, including the new `SourcePauseTests`, `ThrottleSignalHandlerTests`, and the pause cases in `ProviderBackOffTests`.

Run only the new pause tests:

```bash
dotnet test --filter "FullyQualifiedName~SourcePauseTests"
dotnet test --filter "FullyQualifiedName~ThrottleSignalHandlerTests"
dotnet test --filter "FullyQualifiedName~ProviderBackOffTests"
```

## 2. Pause from a throttling answer (unit level)

Covered by `ProviderBackOffTests`. A scripted upstream returns 429 with `Retry-After: 60`, then the test sends more requests for other locations of the same source.

Expected:
- The first request reaches the source once and gets 503 with `Retry-After` of about 60.
- Requests for other locations during the pause make no upstream call (zero additional calls to that source).
- Requests for the other source are unaffected.

## 3. Cached results during a pause

Covered by `ProviderBackOffTests`. Warm the cache for one location, start a pause, then request that location.

Expected: 200 with the cached body, no upstream call.

## 4. Pause ends and the source is contacted again

Covered by `SourcePauseTests` using a fake clock (`TimeProvider`).

Expected: at the end of the pause, the next request reaches the source, and the log shows the pause end once.

## 5. Live check (optional, limited)

Start the API:

```bash
dotnet run --project src/WeatherAggregator.Api --launch-profile http
```

A healthy request should still return 200 with unchanged fields:

```bash
curl -s -i "http://localhost:5171/api/v1/weather/current?country=us&lat=40.71&lon=-74.01"
```

A real throttling answer cannot be triggered on demand. If one happens during normal use, the log should show a pause start at Warning with the source and wait, and later requests for that source should return 503 with `Retry-After` and no upstream call until the wait passes.

## Checks for the feature to be complete

- `dotnet test WeatherAggregator.sln` passes.
- `README.md` describes the pause and the 503 meaning.
- Public responses for healthy sources are unchanged (SC-004): compare the 200 bodies before and after on the same location.
