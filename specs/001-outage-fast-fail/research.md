# Research: Fast Responses During a Weather Source Outage

Each decision follows the format: Decision, Rationale, Alternatives considered.

## D1. How the time limit is enforced

**Decision**: Add `Microsoft.Extensions.Http.Resilience` and attach a **timeout-only** resilience pipeline to the `NWS` and `EcCanada` named HttpClients (`AddResilienceHandler` with `AddTimeout`). Do not use `AddStandardResilienceHandler`.

**Rationale**: The project memory records the decision to use the Microsoft resilience library. The standard handler, however, adds three retries with jitter, a circuit breaker, and a 30 s total budget. Retries are feature 003 and the breaker is feature 004, and both would change the behavior SC-001 measures. A timeout-only pipeline gives the per-call limit without those side effects.

**Alternatives considered**:
- `AddStandardResilienceHandler`: rejected. It retries and would make the upstream call count in SC-001 higher than the spec allows.
- `HttpClient.Timeout` only: simplest, no new package. Rejected as the sole mechanism because it cannot cap a multi-call lookup (see D2). It is still set as a safety net.
- Hand-built `CancellationTokenSource` per request: works, but the memory note asks for the library.

## D2. What the 10 s limit applies to

**Decision**: The 10 s default is a **whole-lookup budget**. Each call to a source (current or forecast) runs under one `CancellationTokenSource` with that timeout, and each HTTP request inside it also uses the pipeline timeout from D1.

**Rationale**: The NWS path makes up to five sequential calls: points, zone observations (or the station list), then the forecast, plus up to five station calls in parallel on fallback. At 10 s per call, an unresponsive NWS could take about 50 s, which violates SC-003 (503 within 15 s). A whole-lookup budget keeps the response bounded.

**Alternatives considered**:
- Per HTTP request only: rejected. It breaks SC-003 for NWS.
- Per request, with the budget set to 3 s: rejected. It changes the spec's 10 s default.

**Open for the user**: Confirm the budget is per lookup. This is the reading the plan uses.

## D3. Failure record key

**Decision**: Key = `{source}|{lat:F2}|{lon:F2}`, where `source` is `weather.gov` or `weather.gc.ca`, and the coordinates use the same two-decimal rounding as the existing cache keys. EC Canada current and forecast share one record for `weather.gc.ca`.

**Rationale**: The spec defines the record as "for one weather source and one location." Both EC endpoints fail together when the host is down, so one record avoids double-probing. Keying the same as the cache keeps the two aligned.

**Alternatives considered**:
- Separate records per EC endpoint: more precise but contradicts the spec's wording and doubles the failures before cooldown.
- Exact coordinates: fragments records and defeats the per-location purpose.

## D4. Where failure records live

**Decision**: Store failure records in `IMemoryCache`, with an absolute expiration of the cooldown maximum (5 min) after the most recent failure. No separate dictionary.

**Rationale**: Constitution Principle IV names `IMemoryCache` as the caching mechanism. Expiring entries bound memory, which an unbounded `ConcurrentDictionary` keyed by arbitrary coordinates would not do. After 5 min without failures the failure count resets, which matches the doubling model because the cooldown would have ended anyway.

**Alternatives considered**:
- `ConcurrentDictionary`: unbounded growth across distinct coordinates. Rejected.
- Persisting to disk or a database: out of scope, and the spec says single instance with in-memory history.

## D5. Cooldown math and reset

**Decision**: After `n` consecutive failures, cooldown = `min(CooldownStart × 2^(n−1), CooldownMax)`, so 30 s, 60 s, 120 s, 240 s, then 300 s. A successful lookup removes the record.

**Rationale**: Matches FR-002 and FR-003 exactly. Computing with integer powers and clamping avoids overflow.

**Alternatives considered**:
- Jittered cooldown: not in the spec. Deferred.

## D6. Where the cooldown check runs

**Decision**: Check order in each provider method is: (1) cache hit, return; (2) cooldown active, throw `SourceCoolingDownException`; (3) acquire `SemaphoreSlim`; (4) repeat the cache check; (5) repeat the cooldown check; (6) fetch under the lookup budget. Success clears the record. Any exception, timeout, or null result records a failure.

**Rationale**: Step (2) is the fast path, so requests for a cooling location do not queue behind a leader that is still waiting up to 10 s on the source (SC-002). Step (5) covers requests that were already waiting on the lock when the leader failed. Step (1) before (2) satisfies FR-006, so cached results are still served during an outage.

**Alternatives considered**:
- Check the cooldown only inside the lock: simpler, but a cooling location's requests would wait up to 10 s, violating SC-002.

## D7. Null results count as failures

**Decision**: A lookup that returns `null` (no stations, empty forecast, null points response) counts as a failure, as the spec's edge cases require.

**Rationale**: Spec edge cases explicitly list empty or unusable results as failed lookups.

**Alternatives considered**: Treat "no data" as neutral. Rejected by the spec.

## D8. How the cooldown reaches the client

**Decision**: When a provider is cooling down it throws `SourceCoolingDownException(RemainingSeconds)`. `WeatherService` rethrows it instead of turning it into `null`. `WeatherController` catches it, returns the existing 503 body, and sets the `Retry-After` header to the remaining seconds, rounded up. Other failures still return a 503 without the header.

**Rationale**: `WeatherService` currently converts every exception to `null`, which would hide the remaining time. Rethrowing only this one exception type keeps other behavior unchanged, and keeps FR-009 (the 503 body and status are unchanged).

**Alternatives considered**:
- Return a result object from providers: a larger change to every provider signature.
- Put a field on `WeatherObservation`: pollutes the domain model with transport state.

## D9. Configuration

**Decision**: An `UpstreamBackOff` section in `appsettings.json` with `CallTimeoutSeconds` (10), `CooldownStartSeconds` (30), and `CooldownMaxSeconds` (300), bound to `UpstreamBackOffOptions` through `IOptions` and validated at startup. Validation requires each value to be positive and `CooldownStartSeconds ≤ CooldownMaxSeconds`.

**Rationale**: FR-008 requires adjustment without code changes. Startup validation prevents a misconfigured limit from silently disabling back-off.

**Alternatives considered**: Hard-coded constants. Rejected by FR-008.

## D10. Logging

**Decision**: Log at Warning when a cooldown starts (source, location, failure count, cooldown seconds), at Information when a request is skipped during cooldown (source, location, remaining seconds), and at Information when a cooldown clears after success (source, location).

**Rationale**: FR-007 requires cooldown start, skip, and clear to be logged with source and location.

## Summary of open items

- **Confirm D2**: the 10 s limit is per lookup.
- **Verify before coding**: the chosen `Microsoft.Extensions.Http.Resilience` version targets .NET 10 and restores offline or with network access.
- **Pre-existing, out of scope**: placeholder `User-Agent` for api.weather.gov (constitution technology rule).
