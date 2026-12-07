# Contract Delta: Weather API v1 During a Source Outage

Base path: `/api/v1/weather` (see `CLAUDE.md`). This document describes only what changes. Everything not listed stays exactly as it is today (FR-009).

## Endpoints affected

- `GET /api/v1/weather/current?country={us|usa|ca|canada}&lat={lat}&lon={lon}`
- `GET /api/v1/weather/forecast?country={us|usa|ca|canada}&lat={lat}&lon={lon}`

## Responses

| Situation | Status | Body | Headers | Change |
|---|---|---|---|---|
| Healthy source, data found | 200 | Unchanged | Unchanged | None |
| Missing country, invalid coordinates | 400 | Unchanged | Unchanged | None |
| Unsupported country | 503 | `"Weather source unavailable"` | Unchanged | None |
| Source failed or timed out, no cooldown active | 503 | `"Weather source unavailable"` | None | None |
| Location cooling down | 503 | `"Weather source unavailable"` | **`Retry-After: <seconds>`** | **New header** |
| Cached result exists | 200 | Unchanged | Unchanged | None; cache is still served during an outage |

## The new header

- **Name**: `Retry-After`
- **Value**: a whole number of seconds, rounded up from the remaining cooldown. Always ≥ 1.
- **Present only** on 503 responses where a cooldown was active when the response was built.
- **Meaning**: the client should not retry this location before this many seconds have passed. Clients may ignore it.

**Compatibility**: The header is additive. Clients that ignore unknown headers see no difference. This satisfies Constitution Principle V ("Additive, non-breaking fields MAY be added to v1").

## Timing guarantees

- A cooling-down location answers in well under one second, without contacting the source (SC-002).
- A non-responding source produces a 503 within about 10 s, and never more than 15 s (SC-003).

## Not changed

- Routes, query parameters, API version negotiation, and the response DTOs.
- The rate limiter's 429 behavior.
