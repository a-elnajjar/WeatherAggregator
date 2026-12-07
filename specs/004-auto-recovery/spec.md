# Feature Specification: Automatic Recovery After a Weather Source Outage

**Feature Branch**: `004-auto-recovery`

**Created**: 2026-12-07

**Status**: Draft

**Input**: User description: "Automatic recovery after a weather source outage (User Story 4 of the upstream back-off feature). After a source has been failing and then comes back, the API resumes normal operation on its own, without a restart or manual action. After a sustained run of failures, the API pauses calls to that source and then sends only a few trial calls before resuming."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Automatic recovery (Priority: P2)

As an operator, after a source has been failing and then comes back, the API resumes normal operation on its own, without a restart or manual action.

**Why this priority**: A back-off that never lifts would turn a temporary upstream problem into a permanent one.

**Independent Test**: Make a source fail until the API stops calling it, make it healthy, wait out the pause, and confirm the next requests succeed and later requests are served normally.

**Acceptance Scenarios**:

1. **Given** the API has paused calls to a failing source, **When** the pause ends and the source is healthy, **Then** the next request reaches the source and succeeds, and normal operation resumes.
2. **Given** the pause has ended but the source is still failing, **When** trial calls are made, **Then** only the limited number of trial calls are made, and the API pauses again for a longer period.

### Edge Cases

- A successful trial call returns the source to normal operation. Later failures start the back-off again from the beginning.
- A successful lookup for one location does not clear the pause on the source for other locations.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: After a sustained run of failed calls to a source, the system MUST pause calls to that source for a pause period, then allow only a limited number of trial calls before resuming normal operation. The default run length is 5 failed calls, and the default trial count is 3.
- **FR-002**: A successful trial call MUST return the source to normal operation and reset its back-off.
- **FR-003**: A failed trial call MUST extend the pause for a longer period, up to the configured maximum.
- **FR-004**: The system MUST log pause start, trial calls, and resume, with the source involved.
- **FR-005**: Recovery MUST happen without a restart or manual action.

### Key Entities

- **Source health**: For one weather source, its state: normal, paused until a given time, or trial calls in progress.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: After a source recovers, normal responses resume within one pause period, with no restart or manual action.
- **SC-002**: While a source is being probed after a pause, no more than the configured trial count of calls reach it before the result is known.
- **SC-003**: After a failed trial, the next pause is longer than the previous one, up to the configured maximum.

## Assumptions

- Scope is limited to User Story 4. Stated-wait throttling (002), retries (003), and per-location isolation (005) are out of scope.
- The per-location cooldown from feature 001 is separate from this source-level pause.
- The pause length, its maximum, and the run length and trial count are adjustable through configuration.
- The planning step decides how the pause and trial calls are built.
