# Data Model: Fast Responses During a Weather Source Outage

No database. All state is in-memory on a single instance.

## Failure record

Represents the back-off state for one weather source and one location.

| Field | Type | Rules |
|---|---|---|
| Key | string | `{source}|{lat:F2}|{lon:F2}`; `source` is `weather.gov` or `weather.gc.ca` (research.md D3) |
| ConsecutiveFailures | integer | ≥ 1 while the record exists; reset by deletion on success |
| NextAllowedAt | UTC timestamp | `FailedAt + cooldown(ConsecutiveFailures)`; no lookup before this time |

**Cooldown rule**: `cooldown(n) = min(CooldownStartSeconds × 2^(n−1), CooldownMaxSeconds)`.

| Consecutive failures | Cooldown (defaults) |
|---|---|
| 1 | 30 s |
| 2 | 60 s |
| 3 | 120 s |
| 4 | 240 s |
| 5 and above | 300 s |

**Lifecycle**:
- **Created or updated** when a lookup fails: exception, call-budget timeout, or `null` result. `ConsecutiveFailures` increments and `NextAllowedAt` is recomputed.
- **Read** before every lookup, on the fast path and inside the lock.
- **Deleted** when a lookup succeeds (FR-003).
- **Expires** automatically 5 min after the most recent failure, held as an `IMemoryCache` entry (research.md D4).

## Back-off options

Bound from the `UpstreamBackOff` configuration section.

| Setting | Default | Validation |
|---|---|---|
| CallTimeoutSeconds | 10 | > 0. Per-lookup budget (research.md D2) |
| CooldownStartSeconds | 30 | > 0 |
| CooldownMaxSeconds | 300 | ≥ CooldownStartSeconds |

Validated at startup. An invalid value stops the application from starting with a clear message.

## Cooldown exception

`SourceCoolingDownException` carries `RemainingSeconds` (double, ≥ 0), the time until `NextAllowedAt`. It is internal to the service layer and never reaches the response body. The controller uses it only to set the `Retry-After` header (contracts/weather-api-v1.md).

## Unchanged entities

`WeatherObservation`, `ForecastPeriod`, `WeatherCurrentDto`, `WeatherForecastDto`, and the external DTOs are not changed.
