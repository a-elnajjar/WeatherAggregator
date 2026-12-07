# Feature Specification: Absorb Brief Weather Source Failures

**Feature Branch**: `003-transient-retry`

**Created**: 2026-12-07

**Status**: Draft

**Input**: User description: "Absorb brief weather source failures (User Story 3 of the upstream back-off feature). When a weather source has a short, one-off failure such as a single timeout or temporary server error, the API tries again a small number of times with increasing pauses, so clients usually still get their data. Invalid requests are not retried."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Absorb brief upstream hiccups (Priority: P2)

As an API client, when a weather source has a short, one-off failure (a single timeout or temporary server error), I still usually get my data, because the API tries again a small number of times with increasing pauses.

**Why this priority**: Most upstream failures are momentary. A limited retry hides them from clients without adding sustained load.

**Independent Test**: Make a source fail once and then succeed, and confirm the client receives weather data. Make it fail permanently and confirm retries stop at the limit.

**Acceptance Scenarios**:

1. **Given** a source fails once with a temporary error and then recovers, **When** a client requests weather, **Then** the client receives the weather data.
2. **Given** a source keeps failing with temporary errors, **When** a client requests weather, **Then** the API stops retrying at the configured limit and returns the "source unavailable" response.
3. **Given** a source rejects a request as invalid, **When** the API receives that answer, **Then** it does not retry.

### Edge Cases

- A retry may succeed after an earlier attempt timed out. The time limit from feature 001 applies to each attempt.
- Pauses between retries grow and include some randomness, so retries from concurrent requests do not arrive together.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST retry a call that failed temporarily (timeout, network error, temporary server error, or "too many requests") a limited number of times, with growing, slightly randomized pauses. The default is 2 retries.
- **FR-002**: The system MUST NOT retry a call that failed because the request was rejected as invalid.
- **FR-003**: When retries are exhausted, the failure MUST count as one failed lookup for the location cooldown defined in feature 001.
- **FR-004**: Each retry attempt MUST be logged with the source, the location, and the attempt number.
- **FR-005**: The retry count and pause growth MUST be adjustable through configuration without code changes.

### Key Entities

- **Retry policy**: The retry count and pause settings applied to each source call.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A single temporary failure followed by recovery is hidden from the client in at least 95% of attempts.
- **SC-002**: When a source keeps failing, no more than the configured retry count of attempts is made per client request.
- **SC-003**: An invalid request is sent to the source once, with no retries.
- **SC-004**: For healthy sources, responses are unchanged.

## Assumptions

- The default retry count is 2, consistent with the defaults in feature 001.
- Scope is limited to User Story 3. Throttling waits (002), recovery probing (004), and per-location isolation (005) are out of scope.
- The planning step decides how retries are built.
