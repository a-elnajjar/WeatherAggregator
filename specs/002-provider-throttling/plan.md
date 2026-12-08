# Implementation Plan: Respect Weather Source Throttling

**Branch**: `002-provider-throttling` | **Date**: 2026-12-07 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/002-provider-throttling/spec.md`

## Summary

When weather.gov or weather.gc.ca answers with HTTP 429, or HTTP 503 with a `Retry-After` header, the API pauses all calls to that source. The pause lasts the stated wait, capped at `CooldownMaxSeconds`. Without a usable wait, it starts at `CooldownStartSeconds` and doubles with each consecutive throttling answer from that source, capped the same way. While paused, the API answers without contacting the source: cached results are still served, and other uncached requests get the existing 503 with `Retry-After`. The count resets after a successful call to that source.

Technical approach: a `DelegatingHandler` on each upstream HttpClient sees every response, so it can read the headers and record the pause. The providers check the pause before taking the lock and again inside it, and they throw the existing `SourceCoolingDownException`, so the controller and public contract need no change. The pause state lives in `IMemoryCache` next to the feature 001 failure records.

## Technical Context

**Language/Version**: C# on .NET SDK 10 (`net10.0`)

**Primary Dependencies**: ASP.NET Core, `Microsoft.Extensions.Http.Resilience` (already referenced, timeout-only pipeline from feature 001), `Microsoft.Extensions.Caching.Memory`

**Storage**: In-memory only (`IMemoryCache`). The spec assumes a single instance.

**Testing**: xUnit in `tests/WeatherAggregator.Api.Tests`. Existing `ScriptedHandler` fake handler and `ProviderBackOffTests` harness.

**Target Platform**: Linux container (port 8080) and local Windows/macOS development

**Project Type**: web-service

**Performance Goals**: While paused, respond in under 1 s (SC-003). Upstream calls during a pause: zero (SC-001).

**Constraints**: Public v1 contract unchanged (FR-009). Throttling of one source must not affect the other (FR-005, SC-004). Limits come from the existing `UpstreamBackOff` section; no new settings.

**Scale/Scope**: Two upstream sources, one process.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Layered Provider Architecture | Pass | Pause logic lives in the provider layer and the upstream HttpClient handler. The controller still calls only `IWeatherService`. |
| II. Data Fidelity and Unit Normalization | Pass | No change to parsing or units. |
| III. Test Coverage | Pass with work | New tests for the pause state, Retry-After parsing, the handler, and provider behavior are required in the same change (tasks phase). |
| IV. Caching and Upstream Protection | Pass | Improves upstream protection. The cache-miss path keeps the `SemaphoreSlim(1,1)` double-checked lock; the pause is checked before and inside the lock, as feature 001 does for location cooldowns. Cached results remain served (spec clarification). |
| V. Versioned Public API | Pass | The 503 status and body are unchanged. `Retry-After` is already additive in v1 (feature 001 contract). No new fields. |
| Technology and Operational | Pass | `User-Agent` requirement untouched. Port and launch profile untouched. |
| Development Workflow | Pass with work | `README.md` must describe the pause (behavior change to the 503 meaning). Endpoints and codes do not change. |

No violations, so Complexity Tracking is empty.

**Post-design re-check**: Pass. The design adds one handler and one state class, reuses the existing exception, controller, and config section, and adds no new endpoint or status code.

## Project Structure

### Documentation (this feature)

```text
specs/002-provider-throttling/
├── plan.md              # This file
├── research.md          # Phase 0 decisions (T1–T8)
├── data-model.md        # Source pause entity and rules
├── quickstart.md        # Validation steps
├── checklists/
│   └── requirements.md
└── spec.md
```

No new contract file. The public response is unchanged from [feature 001's contract](../001-outage-fast-fail/contracts/weather-api-v1.md), which already defines the 503 with an optional `Retry-After`.

### Source Code (repository root)

```text
src/WeatherAggregator.Api/
├── Program.cs                                   # register SourcePause, add throttle handler to NWS and EcCanada clients
├── Services/
│   ├── ThrottleSignalHandler.cs                 # NEW: DelegatingHandler; records throttling and success per response
│   ├── UpstreamBackOff.cs                       # adds per-source pause state, Retry-After handling, reset on success
│   ├── SourceCoolingDownException.cs            # reused for pause 503 + Retry-After
│   ├── NwsProvider.cs                           # failure path surfaces pause
│   └── EnvCanadaProvider.cs                     # same, for current and forecast
└── README.md (repo root)                        # document the pause

tests/WeatherAggregator.Api.Tests/
├── SourcePauseTests.cs                          # NEW: wait math, Retry-After parsing, cap, reset, scoping
├── ThrottleSignalHandlerTests.cs                # NEW: 429, 503+Retry-After, 503 without header, 2xx reset, short-circuit
└── ProviderBackOffTests.cs                      # extend: pause blocks calls, cached served, other source unaffected, no location cooldown from throttle
```

**Structure Decision**: Keep the feature inside the existing provider layer and the `Services/` folder, next to the feature 001 back-off code, so the two mechanisms share one exception and one configuration section. No new project or layer.

## Complexity Tracking

Not applicable. No constitution violations.
