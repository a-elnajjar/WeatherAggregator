# Research: Respect Weather Source Throttling

Decisions T1–T8 cover the open design points for feature 002. Feature 001 decisions D1–D10 still apply unless noted here.

## T1: Where the throttling signal is detected

**Decision**: A `DelegatingHandler` (`ThrottleSignalHandler`) is added to the `NWS` and `EcCanada` HttpClients. It inspects every response before it returns to the provider.

**Rationale**: The signal lives in the response status and headers. `GetFromJsonAsync` (NWS) throws an `HttpRequestException` that carries only the status code, not the headers, so the provider cannot read `Retry-After` from the exception. EC Canada uses `GetAsync` and could read headers, but two different detection points would drift apart. The handler sees every upstream call in both providers, including the NWS zone, station, and forecast calls.

**Alternatives considered**:
- Parse the status in each provider: duplicates logic, and NWS would need the exception to expose headers.
- Resilience retry/circuit-breaker strategy: out of scope (feature 003/004), and the standard handler adds retries that the spec forbids here.

## T2: Signal rules

**Decision**: A response is a throttling answer when its status is 429, or its status is 503 and it has a `Retry-After` header. A 2xx response received after a pause has ended resets the pause count (see T4). Other statuses are ignored by this feature.

**Rationale**: Matches the 2026-12-07 clarification. A 503 without `Retry-After` is an outage (feature 001), not a request to slow down.

## T3: Parsing `Retry-After`

**Decision**: Accept delta-seconds (a non-negative whole number) or an HTTP-date. The stated wait is `max(0, date − now)` for dates. A value that is missing, empty, negative, or unparseable is "no usable wait". A stated wait is capped at `CooldownMaxSeconds`. A stated wait of 0 is treated as "no usable wait" (avoids a zero-length pause that would only add a retry loop).

**Rationale**: RFC 9110 defines both forms. Treating 0 as unusable prevents a zero-length pause from defeating the purpose.

## T4: Pause length and the consecutive count

**Decision**:
- Each throttling answer that starts a new pause increments the source's consecutive count `n`, whether or not it carries a usable wait. Answers arriving during a pause do not increment it and never shorten the wait.
- With a usable stated wait: pause = `min(stated, CooldownMaxSeconds)`.
- Without one: pause = `ComputeCooldown(n, CooldownStartSeconds, CooldownMaxSeconds)`, reusing feature 001's function (30, 60, 120, 240, 300 with defaults).
- The count resets to 0 on a 2xx from that source received after the pause ends. A 2xx during a pause is ignored.

**Rationale**: Matches the clarification (doubling for default waits, reset on success). Counting stated-wait throttles too keeps the escalation consistent if a source alternates between stating and omitting the wait.

## T5: Where the pause state lives

**Decision**: The existing singleton `UpstreamBackOff` holds one record per source (same cache, options, clock and logger as the location cooldown, and no provider constructor changes). It keeps one record per source in `IMemoryCache`, keyed `pause|{source}`, with `ConsecutiveThrottles`, `PausedUntil`, and an `EndLogged` flag. The record has no expiration, which is safe because the number of sources is fixed at two. Read-modify-write updates are guarded by a small `lock` so concurrent throttling answers cannot lose increments.

**Rationale**: Reuses the cache pattern the constitution requires (Principle IV). No expiration is needed for correctness: the count must survive until the next success, and a permanently throttled source is exactly the case where the count should keep growing.

**Alternatives considered**: A `ConcurrentDictionary` would also work but would diverge from the `IMemoryCache` convention used by feature 001.

## T6: Check order in the providers

**Decision**: Both providers check in this order:
1. Cache hit → return the cached result (spec clarification: cached results are served during a pause).
2. Source pause active → throw `SourceCoolingDownException` with the remaining seconds.
3. Location cooldown active → throw `SourceCoolingDownException` (feature 001 D6).
4. Take `fetchLock`, repeat steps 1–3, then fetch.

**Rationale**: Step 1 keeps cached results; steps 2 and 3 are fast paths that do not wait on the lock (SC-003). The pause check comes before the location check so the reported wait is the source's wait.

## T7: Stopping mid-lookup

**Decision**: `ThrottleSignalHandler` checks the pause before sending each request. If the source is paused, it throws `SourceCoolingDownException` without contacting the source.

**Rationale**: An NWS lookup makes several sequential calls. A 429 on the first call must stop the rest of that lookup, not just the next request. The provider-level check (T6) covers requests that start during a pause; this covers calls that start before the pause and continue after it.

**Edge case**: `SourceCoolingDownException` thrown inside a `DelegatingHandler` propagates unchanged through `HttpClient`, so the providers see it directly.

## T8: Surfacing the pause in provider failure paths

**Decision**:
- A throttled lookup is not a location failure. `RecordFailure` is skipped while the source is paused, so the location is not left in a 30-second location cooldown after the pause ends (spec FR-004: the next request must reach the source).
- When a fetch fails (exception) or returns null, and the source is now paused, the provider throws `SourceCoolingDownException` with the remaining pause, instead of returning null or rethrowing the raw error.

**Rationale**: Without this, a NWS 429 surfaces as an `HttpRequestException`, `WeatherService` logs it and returns null, and the controller returns 503 without `Retry-After`. EC Canada returns null on a 429, which has the same effect. Converting the failure in the provider keeps the controller and `WeatherService` unchanged.

## Carried forward (no change)

- D1 timeout-only pipeline and D2 whole-lookup budget (open decision from feature 001 still applies).
- D3 failure key format, D4 IMemoryCache expiry, D5 cooldown math, D7 null counts as failure, D8 exception and `Retry-After` path, D10 logging style.
