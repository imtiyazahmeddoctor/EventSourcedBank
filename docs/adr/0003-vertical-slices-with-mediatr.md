# ADR-0003: Vertical Slices with MediatR

- **Status:** Accepted
- **Date:** 2026-04

## Context

For structuring the Application layer, two common approaches are:

1. **Traditional layered organization.** Group by technical concern: `Controllers/`, `Services/`, `Repositories/`. One controller handles all account operations; one service class contains all account methods.
2. **Vertical slices.** Group by feature. Everything needed for "Deposit money" (command, validator, handler, endpoint wiring) lives in one folder.

## Decision

Use **vertical slices dispatched via MediatR**, within a Clean Architecture outer shell.

## Rationale

- **Feature locality.** To understand or modify "Deposit," open one folder. No hunting across `IAccountService`, `AccountService`, `IAccountRepository`, `AccountRepository`.
- **Zero shared service interfaces.** Each slice has its own command, handler, validator. Changes to Deposit cannot accidentally break Withdraw.
- **Natural CQRS alignment.** Commands and queries are both MediatR requests, but they're clearly separated by folder and by the store they hit (write repo vs read store).
- **Minimal ceremony.** A new feature = a new folder with 2-4 small classes. No interface + implementation + DI registration per service.
- **Pipeline behaviors available.** MediatR's `IPipelineBehavior` gives us a single place to add cross-cutting concerns (validation, logging, transactions) without coupling handlers.

## Consequences

### Positive
- Readable, feature-focused code.
- Easy to add, modify, or delete features.
- Tests are feature-scoped.

### Negative
- Some duplication between similar slices (accepted as a feature, not a bug).
- Developers used to service-layer patterns may find it unfamiliar.

## Alternatives Considered

- **Traditional layered.** Standard in most .NET codebases but drifts into god-services as features grow.
- **Slices without MediatR.** Works but loses pipeline behaviors and the dispatch indirection that makes testing handlers trivial.
