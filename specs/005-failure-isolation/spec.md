# Feature Specification: Contain Weather Source Failures

**Feature Branch**: `005-failure-isolation`

**Created**: 2026-12-07

**Status**: Draft

**Input**: User description: "Contain weather source failures (User Story 5 of the upstream back-off feature). A problem with one weather source or one location does not slow down requests for the other source, or for other locations. Today a single slow lookup holds up all other lookups for the same source."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Failures stay contained (Priority: P3)

As an API client, a problem with one weather source or one location does not slow down requests for the other source, or for locations whose data is already available.

**Why this priority**: Today a single slow lookup holds up all other lookups for the same source, so one bad location can slow everyone.

**Independent Test**: Make one source hang, then request weather from the other source and for a cached location, and confirm those responses are not delayed.

**Acceptance Scenarios**:

1. **Given** the US source is hanging, **When** a client requests Canadian weather, **Then** the response time is unaffected.
2. **Given** a lookup for location A is slow or failing, **When** a client requests weather for a different location B that is not cached, **Then** the lookup for B is not held up waiting for A.
3. **Given** many concurrent requests for the same uncached location, **When** they arrive together, **Then** they still result in a single lookup to the source.

### Edge Cases

- Many locations fail at once. Each location keeps its own cooldown, so a failing location does not delay a working one.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: A slow or failing lookup for one location MUST NOT delay lookups for other locations.
- **FR-002**: A slow or failing source MUST NOT delay the other weather source.
- **FR-003**: Concurrent requests for the same uncached location MUST result in a single lookup to the source, as they do today.
- **FR-004**: Failure history and cooldown MUST be tracked per location, so a failing location does not affect other locations.

### Key Entities

- **Lookup key**: The combination of source and location that identifies one independent lookup.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: While one source is hanging, response times for the other source stay within 10% of their normal response times.
- **SC-002**: While one location is slow, response times for cached locations and other uncached locations stay within 10% of their normal response times.
- **SC-003**: 100 simultaneous requests for the same uncached location produce a single lookup to the source.

## Assumptions

- Current behavior uses one lock per source, which this feature replaces with one lock per lookup key.
- Scope is limited to User Story 5. Retries (feature 003), throttling waits (002), and source recovery (004) are out of scope.
- The planning step decides how the isolation is built.
