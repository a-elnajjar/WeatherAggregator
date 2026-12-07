# Data Model: Respect Weather Source Throttling

## Source pause

One record per upstream source. Held in `IMemoryCache` under the key `pause|{source}`, with `source` one of `weather.gov` or `weather.gc.ca`.

| Field | Type | Rules |
|---|---|---|
| `Source` | string | Key component. Fixed set of two values. |
| `ConsecutiveThrottles` | int | Starts at 0. Incremented by each throttling answer that starts a new pause. Reset to 0 by a 2xx response received after the pause has ended. Must be ≥ 0. |
| `PausedUntil` | DateTimeOffset | Time until which calls to the source are suspended. Set on each throttling answer to `now + pause length`. Must be in the future for the pause to be active. |
| `Reason` | enum: `Stated`, `Default` | `Stated` when the pause came from a usable `Retry-After`; `Default` otherwise. Used for logging. |
| `EndLogged` | bool | Set once the end of a pause has been logged, so the end is logged once per pause. |

### Pause length

Let `n` be `ConsecutiveThrottles` after the increment.

- Usable stated wait `w` (see research.md T3): pause = `min(w, CooldownMaxSeconds)`, reason `Stated`.
- No usable wait: pause = `min(CooldownStartSeconds × 2^(n−1), CooldownMaxSeconds)`, reason `Default`. This is `UpstreamBackOff.ComputeCooldown` from feature 001.

Defaults: start 30 s, maximum 300 s (from the `UpstreamBackOff` section).

### State transitions

```text
Clear ── throttling answer ──▶ Active (count = 1)
Active ── throttling answer ──▶ Active (count unchanged; wait extended if longer, never shortened)
Active ── 2xx from source ──▶ Active (ignored: the call was already in flight)
Active ── expires ──▶ Expired (count kept)
Expired ── throttling answer ──▶ Active (count + 1)
Expired ── 2xx from source ──▶ Clear (count = 0)
```

NWS requests several stations in parallel, so one burst can return both successes and several throttling answers. These rules keep that burst from cancelling the pause or escalating it more than once.

## Changes to existing configuration

None. The feature uses the existing `UpstreamBackOff` section (`CooldownStartSeconds`, `CooldownMaxSeconds`). `CallTimeoutSeconds` is unchanged.

## Relationship to feature 001 entities

| Entity | Key | Affected by a pause? |
|---|---|---|
| Failure record (feature 001) | `{source}|{lat:F2}|{lon:F2}` | Not created for a throttled lookup (research.md T8). Existing records are unchanged. |
| Source pause (this feature) | `pause|{source}` | Blocks all uncached lookups for that source. |
| Cached result (feature 001) | per provider cache key | Served during a pause (spec clarification). |
