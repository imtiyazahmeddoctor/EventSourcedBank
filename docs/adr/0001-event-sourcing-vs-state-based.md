# ADR-0001: Event Sourcing over State-Based Persistence

- **Status:** Accepted
- **Date:** 2026-04

## Context

A banking demo needs to persist account state. The two broad options are:

1. **State-based** — store current state (one row per account with a balance column). Updates mutate the row in place.
2. **Event-sourced** — store the stream of events that happened; current state is derived by replay.

## Decision

Use **event sourcing** with EventStoreDB as the write-side source of truth.

## Rationale

- **Audit by default.** Every balance change is a first-class, immutable record. A state-based system loses this information the moment the row is updated.
- **Temporal queries.** "What was the balance last Tuesday at 3pm?" becomes a simple replay-up-to-position operation. Impossible in a state-based model without bolt-on history tables.
- **Rebuildable read models.** If a projection has a bug or we need a new view of the data, we drop the read DB and replay. State-based systems require backfill jobs.
- **Domain fit.** Banking is the textbook event-sourcing domain. Regulators *require* complete audit trails; this architecture gives them to us for free.
- **Portfolio signal.** For this project specifically, event sourcing is the single most valuable architectural pattern to demonstrate, and banking is the clearest way to demonstrate it.

## Consequences

### Positive
- Complete history, free audit, time-travel queries, rebuildable read models.
- Domain behaviors are expressed as explicit events — more discoverable than CRUD.
- Natural fit with CQRS for fast reads without compromising write-side integrity.

### Negative
- Two data stores to operate (ESDB + Postgres) instead of one.
- Eventual consistency between write and read sides — must be handled in UI/API contracts.
- Event schema evolution is a real concern — events are forever, so we can only add, never retroactively change.
- Higher learning curve for engineers unfamiliar with the pattern.

## Alternatives Considered

- **State-based with history table.** Cheaper operationally, but the audit trail is a separate concern bolted on, not a first-class part of the model. Easy to forget to update.
- **Marten (events on top of Postgres).** Simpler ops (one DB), but hides some of the mechanics we want to demonstrate. See ADR-0002.
