# ADR-0002: EventStoreDB over Marten

- **Status:** Accepted
- **Date:** 2026-04

## Context

Given the decision in ADR-0001 to use event sourcing, we must pick an event store. The two realistic options in the .NET ecosystem are:

1. **Marten** — events on top of PostgreSQL. One database, one connection string, one backup.
2. **EventStoreDB (ESDB)** — a purpose-built event store with streams, subscriptions, and projections as native concepts.

## Decision

Use **EventStoreDB** for the event store; use PostgreSQL for read models only.

## Rationale

- **Purpose-built streams.** ESDB models "one stream per aggregate" natively, with optimistic concurrency baked into the append protocol. Marten provides similar behavior through its API on top of Postgres.
- **Catch-up subscriptions with resume.** ESDB subscriptions expose a `Position` cursor we persist as a checkpoint; on restart, we resume exactly where we left off. This is the production-grade pattern for projectors and worth demonstrating.
- **Filtered subscriptions.** ESDB's subscription filter lets us ignore system events trivially.
- **Signal over simplicity.** For a portfolio project whose explicit goal is to demonstrate event-sourcing depth, the specialist tool sends a stronger signal than the general-purpose Postgres-backed option.

## Consequences

### Positive
- The event store is a first-class citizen with a protocol designed for this job.
- Subscriptions, projections, and concurrency semantics are demonstrated in their most direct form.
- Running two databases mirrors real production event-sourcing systems.

### Negative
- Two data stores to operate and back up instead of one.
- Smaller community than Postgres; fewer Stack Overflow answers.
- Operational complexity is higher — would recommend Marten for most real-world small teams.

## Alternatives Considered

- **Marten.** Would be the right choice for most small teams building their first event-sourced system. Chosen against here for signal reasons specific to this portfolio context.
- **Roll-your-own in Postgres.** Doable but re-implements concurrency, subscriptions, and checkpoints — all of which are the value proposition of picking a real tool.
