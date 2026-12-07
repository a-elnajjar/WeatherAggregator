# WeatherAggregator Constitution

## Core Principles

### I. Layered Provider Architecture

Requests MUST flow `WeatherController` → `IWeatherService` → a country-specific provider:
`INwsProvider` for `us`/`usa`, `IEnvCanadaProvider` for `ca`/`canada`.
External upstream DTOs are `internal` and MUST NOT leave the provider layer.
Providers MUST return the internal `WeatherObservation` model. Only
`Mappers/WeatherObservationMapper.cs` converts it into public DTOs.
Controllers MUST NOT call providers directly.
Rationale: upstream schema changes stay contained within one layer.

### II. Data Fidelity and Unit Normalization

- Temperatures returned by the API MUST be in degrees Celsius for every provider.
  Upstream Fahrenheit values MUST be converted with `(°F − 32) × 5 / 9`.
- A temperature with missing or unsupported unit metadata MUST fail the request.
  It MUST NOT be reported in an unknown unit.
- Unavailable measurements MUST be returned as `null`. They MUST NOT be filled
  from another station or another observation.
- All current measurements MUST come from the single station named in `location`.
  Rationale: mixing stations produces a reading that no station reported.

### III. Test Coverage of Selection and Conversion Logic

- Station selection, temperature normalization, and wind-speed conversion MUST be
  covered by automated tests in `tests/WeatherAggregator.Api.Tests`.
- Changes to these behaviors MUST add or update tests in the same change.
- `dotnet test WeatherAggregator.sln` MUST pass before merge.
- Rationale: the fallback order and unit rules are subtle and easy to regress.

### IV. Caching and Upstream Protection

- Each provider MUST be registered as a singleton and MUST cache results in
  `IMemoryCache` with a 10-minute TTL.
- Cache misses MUST use the shared `SemaphoreSlim(1,1)` with double-checked locking,
  so concurrent requests do not trigger duplicate upstream calls.
- NWS current observations and forecasts MUST share one cached result.
  EC Canada current observations and forecasts MUST be cached independently.
- Rationale: the upstream services are public and rate-sensitive. A thundering
  herd on a cache miss is the failure this principle prevents.

### V. Versioned Public API

- All endpoints MUST be served under `/api/v{major}`. The current major version is `1`.
- Breaking changes to request parameters, response fields, or status codes MUST be
  introduced under a new major version. The v1 contract MUST NOT change incompatibly.
- Additive, non-breaking fields MAY be added to v1.
- Status codes are part of the contract: missing country codes or out-of-range
  coordinates MUST return `400`. An unsupported country or an unavailable source
  MUST return `503`.

## Technology and Operational Constraints

- The runtime is .NET SDK 10. The solution MUST build with `dotnet build`.
- Local development MUST use `--launch-profile http`. The HTTPS profile triggers a
  `UseHttpsRedirection` 307 loop during development.
- Requests to `api.weather.gov` MUST send a descriptive `User-Agent` header.
- The container image MUST listen on port `8080`.
- The root-level `WeatherAggregator.csproj`, `Controllers/`, and `Services/` are a
  legacy copy outside the solution. They MUST NOT receive new code.

## Development Workflow

- Changes that alter endpoints, error codes, or data-source rules MUST update
  `README.md` in the same change.
- Commit messages MUST be a short imperative summary of the change, matching the
  existing history (for example, "Refactor weather data models and converters").
- Pull requests MUST pass `dotnet test WeatherAggregator.sln` and MUST be checked
  against Principles I–V.

## Governance

- This constitution supersedes other practices in this repository where they conflict.
  `CLAUDE.md` provides runtime guidance for development tooling and MUST NOT contradict
  this document.
- Amendments are proposed by pull request that modifies
  `.specify/memory/constitution.md`. The PR description MUST summarize the Sync Impact
  Report, and a project maintainer MUST approve the change.
- Versioning follows semantic versioning:
  - MAJOR: removing or redefining a principle or governance rule
  - MINOR: adding a principle or section, or materially expanding guidance
  - PATCH: clarifications, wording, and typo fixes
- Compliance review: every pull request MUST be checked against Principles I–V.
  Any deviation MUST be justified in the PR description or the change MUST be revised.

**Version**: 1.0.0 | **Ratified**: TODO(RATIFICATION_DATE): original adoption date not recorded in the repo; confirm with the maintainer | **Last Amended**: 2026-12-07
