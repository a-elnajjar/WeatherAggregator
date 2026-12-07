# Feature Specification: Respect Weather Source Throttling

**Feature Branch**: `002-provider-throttling`

**Created**: 2026-12-07

**Status**: Draft

**Input**: User description: "Respect weather source throttling (User Story 2 of the upstream back-off feature). When a weather source tells the API to slow down, for example by rate-limiting it and stating how long to wait, the API pauses all calls to that source for at least the requested time. Ignoring throttling can get the API blocked, turning a short slowdown into a long outage."

## Clarifications

### Session 2026-12-07

- Q: While a weather source is paused, should clients whose location already has a cached result still receive that cached result? → A: Yes, serve cached results during a pause, as feature 001 does.
- Q: Which responses from the weather source should the API treat as a "slow down" signal? → A: Only HTTP 429 and HTTP 503 with a Retry-After header.
- Q: When a source gives no usable wait time, should the pause use the feature 001 default of 30 seconds, doubling with each repeat, or a flat 30 seconds every time? → A: Start at 30 seconds and double with each consecutive throttle of that source, capped at the 5-minute maximum.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Respect provider throttling (Priority: P1)

As the operator of the API, when a weather source tells us to slow down and states how long to wait, the API pauses all calls to that source for at least that time.

**Why this priority**: Ignoring a provider's throttling signal can get the API blocked, which turns a short slowdown into a long outage.

**Independent Test**: Make a source respond with a throttling answer that states a wait time, then send client requests during and after that wait, and confirm no calls reach the source until the wait has passed.

**Acceptance Scenarios**:

1. **Given** a source states the API must wait 60 seconds, **When** clients make requests during those 60 seconds, **Then** no calls are made to that source and clients receive the "source unavailable" response.
2. **Given** the stated wait has passed, **When** a client makes a request, **Then** the API calls the source again.
3. **Given** a source states a wait longer than the configured maximum, **When** the API applies it, **Then** the pause ends at the maximum.
4. **Given** a source's throttling answer has a missing or invalid wait time, **When** the API applies it, **Then** the default cooldown is used instead.

### Edge Cases

- Throttling from one source pauses only that source, not the other source.
- The pause ends at the configured maximum even if the source stated a longer wait.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: When a source states how long to wait, the system MUST NOT contact that source until that time has passed, up to the configured maximum.
- **FR-002**: When a throttling answer has a missing or invalid wait time, the system MUST pause the whole source for 30 seconds, doubling with each consecutive throttling answer from that source, up to the 5-minute maximum. The count resets after a successful call to that source.
- **FR-003**: While a source is paused, the system MUST answer client requests for that source with the "source unavailable" response immediately, and include the remaining wait when known. Requests for a location with a cached result MUST still receive that cached result, within its normal 10-minute lifetime (feature 001 FR-006).
- **FR-004**: After the pause ends, the next client request for that source MUST contact the source again.
- **FR-005**: A pause MUST apply to the whole source, not to a single location, and MUST NOT affect the other source.
- **FR-006**: The system MUST log each pause start and end, with the source and the wait applied.

### Key Entities

- **Source pause**: For one weather source, the time until which calls to it are suspended, and the reason (stated wait or default).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: When a source states a 60-second wait, no calls reach that source for those 60 seconds.
- **SC-002**: After the wait ends, the next client request reaches the source within one request.
- **SC-003**: While a source is paused, clients receive the "source unavailable" response in under 1 second.
- **SC-004**: While one source is paused, responses from the other source are unchanged.

## Assumptions

- The throttling signal is an HTTP 429 "too many requests" answer, or an HTTP 503 answer that carries a Retry-After header. The stated wait is taken from Retry-After when present and valid.
- Defaults and the maximum wait come from feature 001 and are adjustable through the same configuration.
- Scope is limited to User Story 2. Retries (feature 003), recovery probing (004), and per-location isolation (005) are out of scope.
- The planning step decides how the pause is built.
