# ADR-0005: Simplified Transfer (Trade-off Acknowledged)

- **Status:** Accepted
- **Date:** 2026-04

## Context

A bank transfer touches two aggregates — source and destination. In event sourcing, each aggregate has its own stream, and we cannot atomically append to two streams in a single transaction.

## Decision

For this portfolio project, implement transfer as **sequential debit-then-credit** in the handler: save the `TransferInitiated` event on the source, then save the `TransferReceived` event on the destination.

## Rationale

The "correct" production pattern is a **saga / process manager**: emit `TransferInitiated`, have a saga observe it and trigger the credit, with compensating `TransferFailed` events if the destination rejects. This is more complex and better demonstrated in a dedicated saga project. For this project's scope (demonstrate event sourcing + CQRS + read models), the simplified transfer is sufficient.

## Consequences

### Positive
- Keeps the code readable within a 2-week project scope.
- The `TransferId` on both events enables idempotent reconciliation if needed.

### Negative
- If the handler crashes between the two saves, the system is in an inconsistent state (money debited but not credited). A real bank would compensate via saga or operator intervention.
- Does not demonstrate saga patterns — acknowledged and left for a future project.

## Future Work

In a follow-on project, replace this with a `TransferSaga` that:
1. Listens for `TransferInitiated`
2. Sends a `ReceiveTransfer` command to the destination
3. On failure, emits `TransferRefundRequired` and compensates the source
