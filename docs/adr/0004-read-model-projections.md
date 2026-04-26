# ADR-0004: Read-Model Projections in PostgreSQL

- **Status:** Accepted
- **Date:** 2026-04

## Context

With events as the source of truth in EventStoreDB, we still need fast, flexible querying for the API's `GET` endpoints (current balance, transaction history). Replaying every event on every query is not viable.

## Decision

Maintain **denormalized read models in PostgreSQL**, updated by a background **projector** that subscribes to the ESDB `$all` stream.

## Rationale

- **Right tool for the job.** Postgres excels at indexed relational queries. ESDB excels at append-only event streams. Use each where it shines.
- **Independence of read shape.** The read model is free to look nothing like the event stream. A single event can fan out into multiple read-model updates (e.g., `TransferInitiated` updates both a balance and a transactions row).
- **Rebuildable.** If the projection logic changes or a bug corrupts a read model, drop the table, reset the checkpoint, and replay. Events are immutable — read models are disposable.
- **Resume-from-checkpoint.** The projector persists its `$all` position after each event. On restart, it picks up exactly where it left off.

## Consequences

### Positive
- Fast, flexible queries backed by Postgres indexes.
- Read models can evolve independently of events.
- Corruption in read models is always recoverable.

### Negative
- **Eventual consistency.** A write is visible in the read model milliseconds later, not synchronously. The API returns `201 Created` before the projection runs. Clients that immediately `GET` after `POST` may see stale data. We accept this tradeoff; in production, a `read-your-writes` helper (e.g., wait for projection position >= write position) would be added.
- The projector is a stateful, long-running component that must be monitored.

## Alternatives Considered

- **Queries directly on ESDB.** Simple, but every query replays events — slow and inflexible. Fine for the occasional audit query; wrong for normal API traffic.
- **Dual-write from handlers.** Write the event AND update the read model in one operation. Loses the decoupling benefit and creates consistency problems if one write succeeds and the other fails.
