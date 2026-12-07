# Feature Specification: Fast Responses During a Weather Source Outage

**Feature Branch**: `001-outage-fast-fail`

**Created**: 2026-12-07

**Status**: Draft

**Input**: User description: "Fast responses during a weather source outage (User Story 1 of the upstream back-off feature). When a weather source (weather.gov or weather.gc.ca) is failing or very slow, clients get a quick "source unavailable" response instead of a long wait, and the API stops calling the failing source for every incoming request. Scope: per-call time limit well below the ~100 s default; a per-location failure cooldown that grows with consecutive failures up to a cap, cleared on success; immediate unavailable responses while cooling down, with a wait hint when known; cached results still served during an outage; back-off decisions logged with source and location; limits adjustable through configuration; public v1 contract unchanged for healthy sources. Default values: 10 s call limit, cooldown starting at 30 s doubling to a 5 min maximum. Out of scope: retries (feature 003), source-wide throttling (002), automatic source recovery (004), and lock isolation between locations (005)."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Fast, safe responses during an upstream outage (Priority: P1)

As an API client, when a weather source (weather.gov or weather.gc.ca) is failing or very slow, I receive a quick "source unavailable" response instead of waiting a long time. The API does not keep calling the failing source for every incoming request.

**Why this priority**: This is the reported problem. Repeated calls to a failing source waste resources, slow every client, and risk the source blocking the API.

**Independent Test**: Make one source fail on every call, send many requests for the same location, and confirm clients get a fast unavailable response while the number of calls reaching the source stays small and bounded.

**Acceptance Scenarios**:

1. **Given** a weather source returns errors for every call, **When** many clients request weather for the same location, **Then** the number of calls made to that source is far lower than the number of client requests, and each client receives the "source unavailable" response.
2. **Given** a weather source is not responding, **When** a client requests weather, **Then** the client receives the "source unavailable" response within a short, bounded time rather than waiting for the default network timeout.
3. **Given** a weather source is failing, **When** a client requests weather for a location already held in the cache, **Then** the client still receives the cached result as it does today.
4. **Given** a location's lookup has failed and is cooling down, **When** a client requests that location, **Then** the client receives the "source unavailable" response immediately, with a wait hint when the remaining cooldown is known.

### Edge Cases

- A source returns an empty or unusable result (no stations, no forecast periods). This counts as a failed lookup and starts a cooldown for that location.
- A source does not respond at all. The per-call time limit applies, and the failure counts toward the location's cooldown.
- The service starts while a source is already down. The first requests behave like any other failing lookup.
- Requests for an unsupported country or invalid coordinates are rejected before any source is contacted, as they are today.
- A lookup succeeds after earlier failures. The failure history and cooldown for that location are cleared.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST stop waiting on any single call to a weather source after a time limit. The default limit is 10 seconds, well below the current wait of about 100 seconds.
- **FR-002**: After a failed lookup for a location, the system MUST NOT contact the source for that location until a cooldown has passed. The cooldown starts at 30 seconds by default, doubles with each consecutive failure for that location, and never exceeds 5 minutes.
- **FR-003**: A successful lookup MUST clear the failure history and cooldown for that location.
- **FR-004**: While a location is cooling down, the system MUST answer client requests with the existing "source unavailable" response immediately, without waiting on the source.
- **FR-005**: The "source unavailable" response SHOULD tell the client how many seconds remain before retrying, when that time is known.
- **FR-006**: Results already in the cache MUST continue to be served during an outage, within their normal 10-minute lifetime.
- **FR-007**: The system MUST record each cooldown start, cooldown skip, and cooldown clear in its logs, with the source and location involved.
- **FR-008**: The time limit, cooldown start, and cooldown maximum MUST be adjustable through configuration without code changes.
- **FR-009**: Responses for healthy sources MUST be unchanged: same paths, parameters, response contents, and the 400 and 503 status codes. The retry hint in FR-005 is an addition only.

### Key Entities

- **Failure record**: For one weather source and one location, the count of consecutive failures and the earliest time the next lookup is allowed.
- **Back-off settings**: The adjustable limits: call time limit, cooldown start, and cooldown maximum.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: When a source fails every call, 100 simultaneous requests for the same location cause at most 3 calls to that source during the first cooldown window.
- **SC-002**: While a location is cooling down, clients receive the "source unavailable" response in under 1 second.
- **SC-003**: When a source does not respond at all, clients receive the "source unavailable" response within 15 seconds.
- **SC-004**: For healthy sources, every response matches the response given before this change.

## Assumptions

- The source material is User Story 1 of the combined spec "Upstream Back-off for Weather Providers" in this folder's history. Requirements from that spec that belong to other stories are out of scope here.
- Out of scope: retries of brief failures (feature 003), source-wide throttling waits (002), automatic source recovery (004), and separate locking per location (005).
- Defaults: 10-second call limit; 30-second cooldown start, doubling, 5-minute maximum. All are adjustable per FR-008.
- Results are not served past their normal 10-minute cache lifetime, even during an outage.
- The service runs as a single instance, with failure history held in memory.
- The planning step decides how the time limit, retry handling, and cooldown are built.
