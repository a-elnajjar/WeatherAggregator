# Tasks: Fast Responses During a Weather Source Outage

**Input**: Design documents from `/specs/001-outage-fast-fail/`

**Prerequisites**: plan.md (required), spec.md (required), research.md, data-model.md, contracts/weather-api-v1.md, quickstart.md

**Tests**: Included. The plan lists two test files, and Constitution Principle III requires tests for behavior changes. The spec does not explicitly request TDD, so the test tasks are marked as plan-driven.

**Organization**: This feature has one user story (US1, P1), so the MVP is the whole feature.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: US1 is the only user story in this feature
- Paths are relative to the repository root

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Add the resilience package needed for the per-call timeout (research.md D1)

- [X] T001 Add `Microsoft.Extensions.Http.Resilience` package reference, using a version that targets net10.0, in src/WeatherAggregator.Api/WeatherAggregator.Api.csproj. Confirm `dotnet build` restores it.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Shared configuration, the cooldown exception, and the back-off component that both providers use. No user story work can start until this phase is complete.

**⚠️ CRITICAL**: The US1 provider changes depend on T004 and T005.

- [X] T002 [P] Create src/WeatherAggregator.Api/Services/UpstreamBackOffOptions.cs as a configuration class bound to the `UpstreamBackOff` section, with properties `CallTimeoutSeconds`, `CooldownStartSeconds`, and `CooldownMaxSeconds`. Implement the validation rules in data-model.md "Back-off options" for `CallTimeoutSeconds`, `CooldownStartSeconds`, and `CooldownMaxSeconds`, with defaults 10, 30, and 300.
- [X] T003 [P] Add an `UpstreamBackOff` section to src/WeatherAggregator.Api/appsettings.json with `CallTimeoutSeconds` 10, `CooldownStartSeconds` 30, and `CooldownMaxSeconds` 300 (data-model.md "Back-off options" defaults; FR-008).
- [X] T004 [P] Create src/WeatherAggregator.Api/Services/SourceCoolingDownException.cs carrying `RemainingSeconds` as defined in data-model.md "Cooldown exception.RemainingSeconds" (research.md D8).
- [X] T005 Create src/WeatherAggregator.Api/Services/UpstreamBackOff.cs as a singleton that:
  - stores failure records in `IMemoryCache`, keyed by data-model.md "Failure record.Key" (`{source}|{lat:F2}|{lon:F2}`), with absolute expiration of `CooldownMaxSeconds` after the most recent failure (research.md D3, D4);
  - tracks `Failure record.ConsecutiveFailures` and `Failure record.NextAllowedAt` as defined in data-model.md, and computes the cooldown as `min(CooldownStartSeconds × 2^(n−1), CooldownMaxSeconds)` (data-model.md cooldown table; research.md D5);
  - exposes a check that throws `SourceCoolingDownException` when a cooldown is active, a method to record a failure, and a method to clear the record on success;
  - logs cooldown start at Warning, skip at Information, and clear at Information, each with source and location (FR-007; research.md D10).
  Depends on T002, T004.
- [X] T006 Update src/WeatherAggregator.Api/Program.cs to:
  - bind `UpstreamBackOffOptions` from the `UpstreamBackOff` section with validation at startup (`ValidateOnStart`), per data-model.md "Back-off options";
  - register `UpstreamBackOff` as a singleton;
  - add a timeout-only resilience handler (`AddResilienceHandler` with `AddTimeout`, no retries and no circuit breaker) to the `NWS` and `EcCanada` named HttpClients, using `CallTimeoutSeconds` (research.md D1).
  Depends on T001, T002, T003, T005.
- [X] T007 Confirm the foundational build with `dotnet build` from the repository root. Depends on T006.

**Checkpoint**: Foundation ready. The back-off component and configuration are in place, and both providers can use them.

---

## Phase 3: User Story 1 - Fast, safe responses during an upstream outage (Priority: P1) 🎯 MVP

**Goal**: When weather.gov or weather.gc.ca is failing or slow, clients get a quick "source unavailable" response instead of a long wait. The API stops calling the failing source for every request. Cached results are still served during an outage.

**Independent Test**: Make one source fail on every call, send many requests for the same location, and confirm that clients get a fast 503 while calls to the source stay bounded. The full steps are in quickstart.md.

### Tests for User Story 1 (plan-driven; write first and confirm they fail before T010 and T011)

> **NOTE**: These tests cover the back-off component (T005) and the provider behavior (T010, T011). Write them before the provider changes, and confirm they fail first.

- [X] T008 [P] [US1] Create tests/WeatherAggregator.Api.Tests/UpstreamBackOffTests.cs covering: the cooldown sequence 30 s, 60 s, 120 s, 240 s, then capped at 300 s (data-model.md cooldown table; FR-002); a successful lookup clears the record (FR-003); the cooldown uses the configured start and maximum values (FR-008).
- [X] T009 [P] [US1] Create tests/WeatherAggregator.Api.Tests/ProviderBackOffTests.cs using a fake `HttpMessageHandler`, covering: a call that exceeds the time limit counts as a failure (FR-001); an empty or null result counts as a failure (spec edge cases; research.md D7); a location in cooldown makes no upstream call (FR-004; SC-001); a cached result is served during cooldown (FR-006).

### Implementation for User Story 1

- [X] T010 [US1] Update src/WeatherAggregator.Api/Services/NwsProvider.cs so that `GetCurrentAsync` follows the check order in research.md D6:
  1. return the cached result if present;
  2. check the cooldown before taking the lock, and throw `SourceCoolingDownException` if active;
  3. take `fetchLock`, then repeat steps 1 and 2 inside the lock;
  4. run the fetch under a single `CancellationTokenSource` set to `CallTimeoutSeconds` (research.md D2);
  5. on success, clear the failure record; on exception, timeout, or null result, record a failure and rethrow or return null as today.
  `GetForecastAsync` continues to reuse `GetCurrentAsync`. Depends on T005, T009.
- [X] T011 [US1] Update src/WeatherAggregator.Api/Services/EnvCanadaProvider.cs with the same check order and failure recording for both `GetCurrentAsync` and `GetForecastAsync`. Both methods use one failure record for the `weather.gc.ca` source and location (research.md D3). Depends on T005, T009.
- [X] T012 [US1] Update src/WeatherAggregator.Api/Services/WeatherService.cs so that `GetCurrentAsync` and `GetForecastAsync` rethrow `SourceCoolingDownException` instead of converting it to `null`. All other exceptions keep their current behavior (research.md D8). Depends on T004.
- [X] T013 [US1] Update src/WeatherAggregator.Api/Controllers/WeatherController.cs so that `GetCurrent` and `GetForecast` catch `SourceCoolingDownException`, return the existing 503 body `"Weather source unavailable"`, and set `Retry-After` to the remaining seconds rounded up (at least 1), as specified in contracts/weather-api-v1.md. Depends on T012.

**Checkpoint**: User Story 1 is complete. The behavior in quickstart.md steps 4 to 7 can be demonstrated.

---

## Phase 4: Polish & Cross-Cutting Concerns

**Purpose**: Documentation, verification, and checks that touch the whole feature

- [X] T014 [P] Update README.md to document the `Retry-After` header on 503 responses and the `UpstreamBackOff` configuration settings (Constitution, Development Workflow; contracts/weather-api-v1.md).
- [X] T015 Run `dotnet build` and `dotnet test WeatherAggregator.sln`. Confirm that all existing tests and the new `UpstreamBackOffTests` and `ProviderBackOffTests` pass (Constitution Principle III). Depends on T013.
- [ ] T016 Run quickstart.md steps 3 to 8 against the running API, including the healthy-path check that confirms SC-004. Record the results in the PR description. Depends on T015. **Partly done**: steps 3 (healthy 200s unchanged), 5 (fast 503 and `Retry-After: 30` on the immediate retry), and 6 (cached result served) were run live; a failing lookup was simulated with a location outside weather.gov coverage. Not run: step 4 with the network off (timeout bound), step 5 concurrency against the live API (covered by unit test), step 7 recovery after the cooldown (sandbox blocks the wait), and step 8 config override. Cooldown doubling is covered by unit tests only.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies. Start immediately.
- **Foundational (Phase 2)**: Depends on Setup. Blocks US1.
- **User Story 1 (Phase 3)**: Depends on Foundational. This is the only story.
- **Polish (Phase 4)**: Depends on US1.

### Within User Story 1

- Tests T008 and T009 are written first and must fail before T010 and T011.
- T010 and T011 depend on T005 and can run in parallel (different files).
- T012 depends on T004, then T013 depends on T012.

### Parallel Opportunities

- Setup: T001 runs alone.
- Foundational: T002, T003, and T004 can run in parallel (different files). T005 follows them. Then T006 and T007.
- US1 tests: T008 and T009 can run in parallel.
- US1 implementation: T010 and T011 can run in parallel. T012 can start once T004 is done.
- Polish: T014 can run in parallel with T015.

---

## Implementation Strategy

### MVP (User Story 1 is the whole feature)

1. Complete Phase 1: Setup (T001).
2. Complete Phase 2: Foundational (T002 to T007).
3. Write and confirm the failing tests for US1 (T008, T009).
4. Complete the US1 implementation (T010 to T013).
5. Stop and validate with quickstart.md steps 1 to 8.
6. Complete Polish (T014 to T016).

---

## Notes

- Tasks T008 and T009 are plan-driven tests. The spec does not explicitly request TDD.
- Open decision from plan.md: the 10 s limit applies to the whole lookup, not per HTTP call (research.md D2). T010 and T011 follow that reading. If the user changes it, update T010, T011, and T016.
- Each provider change must keep the existing response shapes and the 200, 400, and 503 status codes (FR-009).
- Commit after each phase, or after each task that changes behavior.
