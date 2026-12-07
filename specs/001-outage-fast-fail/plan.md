# Implementation Plan: Fast Responses During a Weather Source Outage

**Branch**: `001-outage-fast-fail` | **Date**: 2026-12-07 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/001-outage-fast-fail/spec.md`

## Summary

When weather.gov or weather.gc.ca is failing or slow, clients currently wait about 100 seconds and every request reaches the failing source. This feature adds:

1. A **per-lookup time limit** (default 10 s) so a source that does not respond fails fast.
2. A **per-location failure cooldown** (30 s, doubling per consecutive failure, capped at 5 min) that answers requests with the existing 503 immediately while the location is cooling down.
3. **Cache-first serving** unchanged, plus a `Retry-After` header on 503 when the remaining cooldown is known.
4. **Logging** of cooldown start, skip, and clear, and **configuration** of the three limits.

Technical approach: the `NWS` and `EcCanada` HttpClients get a timeout-only resilience pipeline from `Microsoft.Extensions.Http.Resilience` (as decided in the project memory). The cooldown is our own small component, shared by both providers and held in `IMemoryCache`. Both providers keep their existing singleton, `IMemoryCache`, and `SemaphoreSlim` double-checked locking. Retries and circuit breaking are not added here (features 003 and 004).

## Technical Context

**Language/Version**: C# on .NET 10 (`net10.0`), `Nullable` and `ImplicitUsings` enabled

**Primary Dependencies**: ASP.NET Core; Asp.Versioning.Mvc; Swashbuckle; **Microsoft.Extensions.Http.Resilience** (new, timeout-only use)

**Storage**: None. In-memory only: `IMemoryCache` for weather results (10 min) and failure records (bounded by the cooldown maximum). State is lost on restart, which the spec accepts.

**Testing**: xUnit in `tests/WeatherAggregator.Api.Tests`, run with `dotnet test WeatherAggregator.sln`

**Target Platform**: Linux container (port 8080) for deployment; macOS for development (`--launch-profile http`)

**Project Type**: web-service (ASP.NET Core Web API)

**Performance Goals**: From spec SC-001 to SC-004: while a location is cooling down, respond in under 1 s; an unresponsive source produces a 503 within 15 s; at most 3 upstream lookups per cooldown window under 100 concurrent requests; healthy-source responses unchanged.

**Constraints**: Public v1 contract unchanged except the optional `Retry-After` header on 503. No retries (feature 003), no source-wide throttling (002), no automatic recovery beyond the cooldown expiring (004), no per-location locks (005). Single instance.

**Scale/Scope**: Two providers, one shared back-off component, five existing configuration-free files touched, one new options class, about 3 new test classes.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | How this plan complies |
|---|---|---|
| I. Layered Provider Architecture | Pass | The back-off component lives inside the provider layer and is used only by the providers. Controller still calls only `IWeatherService`. The exception `SourceCoolingDownException` is internal to the service layer. |
| II. Data Fidelity and Unit Normalization | Pass | No change to conversion or to `null` handling. Failed lookups return no data; nothing is filled from another station or location. |
| III. Test Coverage of Selection and Conversion Logic | Pass with work | Station selection and conversion are not modified. New back-off logic is still tested (cooldown math, reset on success, timeout counts as failure, cache served during cooldown). Tests are added in the same change. |
| IV. Caching and Upstream Protection | Pass | Providers stay singletons. Caching stays in `IMemoryCache` with the 10-min TTL. The `SemaphoreSlim(1,1)` double-checked locking stays. This feature adds the cooldown check on the fast path and inside the lock, which is what this principle asks for. NWS still shares one cached result; EC Canada still caches current and forecast separately. |
| V. Versioned Public API | Pass with note | Status codes stay 400, 503, and 200. The `Retry-After` header is additive and allowed by "Additive, non-breaking fields MAY be added to v1." It is documented in `contracts/`. |
| Technology: .NET 10, `dotnet build`, http profile | Pass | Package version must be a .NET 10-compatible release. |
| Technology: descriptive `User-Agent` for api.weather.gov | Pre-existing issue | `Program.cs` sends `WeatherApp/1.0 (you@example.com)`, a placeholder. This is outside feature 001. Flagged for the maintainer, not changed here. |
| Development Workflow: update `README.md` for endpoint/error-code changes | Required | The `Retry-After` header and the new `UpstreamBackOff` settings must be documented in `README.md` in the same change. |

**Gate result**: PASS. No unjustified violations. The new package is justified in Complexity Tracking.

## Project Structure

### Documentation (this feature)

```text
specs/001-outage-fast-fail/
├── plan.md              # This file
├── research.md          # Phase 0 decisions
├── data-model.md        # Phase 1 entities and settings
├── quickstart.md        # Phase 1 validation guide
├── contracts/
│   └── weather-api-v1.md  # Phase 1 HTTP contract delta
├── spec.md
├── checklists/
└── tasks.md             # Created later by /speckit-tasks (NOT created by /speckit-plan)
```

### Source Code (repository root)

```text
src/WeatherAggregator.Api/
├── Program.cs                         # MODIFIED: resilience timeout on NWS and EcCanada clients; bind UpstreamBackOff options
├── appsettings.json                   # MODIFIED: UpstreamBackOff section with defaults
├── WeatherAggregator.Api.csproj       # MODIFIED: add Microsoft.Extensions.Http.Resilience
├── Controllers/
│   └── WeatherController.cs           # MODIFIED: catch SourceCoolingDownException, set Retry-After on 503
├── Services/
│   ├── WeatherService.cs              # MODIFIED: rethrow SourceCoolingDownException instead of converting to null
│   ├── NwsProvider.cs                 # MODIFIED: cooldown check (fast path + in lock), lookup time budget, record success/failure
│   ├── EnvCanadaProvider.cs           # MODIFIED: same as NwsProvider, for current and forecast
│   ├── UpstreamBackOff.cs             # NEW: failure records, cooldown math, logging
│   ├── UpstreamBackOffOptions.cs      # NEW: bound from configuration, validated
│   └── SourceCoolingDownException.cs  # NEW: carries remaining cooldown seconds
README.md                              # MODIFIED: Retry-After and UpstreamBackOff settings

tests/WeatherAggregator.Api.Tests/
├── UpstreamBackOffTests.cs            # NEW: cooldown math, reset, cap, cache served during cooldown
└── ProviderBackOffTests.cs            # NEW: fake HttpMessageHandler, timeout counts as failure, fast 503 while cooling
```

**Structure Decision**: Single ASP.NET Core project, consistent with the existing layout. The back-off component sits in `Services/` next to the providers it protects, rather than in a new top-level folder, so the provider layer stays self-contained (Principle I).

## Complexity Tracking

> Fill ONLY if Constitution Check has violations that must be justified

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| New package `Microsoft.Extensions.Http.Resilience` | Project decision (memory note, 2026-12-07) to use the Microsoft resilience library for upstream timeouts | Using only `HttpClient.Timeout` is simpler but does not cover the whole multi-call NWS lookup. Accepted as a decision, but the lookup budget in research.md D2 still needs a token-based limit. |

## Notes for later phases

- Only the **timeout** part of the library is used here. Its standard handler adds retries and a circuit breaker, which belong to features 003 and 004. See [research.md](research.md) D1.
- Open decision for the user: whether the 10 s limit applies per HTTP request or per whole lookup. The plan assumes per lookup (research.md D2), since the NWS path makes several sequential calls.
