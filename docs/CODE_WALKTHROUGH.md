# Code Walkthrough

Read this alongside the source to understand what each piece does and why it exists. Files are covered in the order you should read them — inside out, Domain first.

## Table of contents

1. [Domain layer](#domain-layer)
2. [Application layer](#application-layer)
3. [Infrastructure layer](#infrastructure-layer)
4. [API layer](#api-layer)
5. [Tests](#tests)
6. [Ops files](#ops-files)

---

## Domain layer

Pure C#, zero external dependencies. This is the heart of the system — business rules live here and nowhere else.

### `Domain/Common/IDomainEvent.cs`

A marker interface every domain event implements. Has `EventId` (unique per event, used for idempotency) and `OccurredAt` (timestamp). Why a marker interface? So Infrastructure can say "give me `IEnumerable<IDomainEvent>`" without knowing about specific event types.

### `Domain/Common/AggregateRoot.cs`

The base class for any aggregate. Three responsibilities:

1. **Track uncommitted events** — events produced by business methods that haven't been saved yet.
2. **Replay events** — rebuild state from a historical stream.
3. **Track version** — the count of events seen, used for optimistic concurrency when saving.

**The key invariant:** state is only ever mutated inside `Apply()`. That means replaying events produces identical state to the original sequence. This is the fundamental invariant of event sourcing — break it and everything else falls apart.

### `Domain/Common/Money.cs`

A value object (`readonly record struct`). Two reasons it exists:

1. **Prevents primitive obsession.** Passing `decimal` everywhere loses context (is that USD? EUR?).
2. **Centralizes rules.** Negative amounts throw; mismatched currencies throw on arithmetic; rounding is consistent (banker's rounding to 2 decimals).

Records give free equality and immutability.

### `Domain/Common/DomainException.cs`

Thrown when business rules are violated. Separate from infrastructure exceptions so the API layer can map it cleanly to HTTP 400.

### `Domain/Accounts/AccountEvents.cs`

All six event types that can happen to an account: `AccountOpened`, `MoneyDeposited`, `MoneyWithdrawn`, `TransferInitiated`, `TransferReceived`, `AccountClosed`.

Three rules every event follows:

- **Past tense name** — the fact already happened.
- **Contains enough data to reconstruct what happened** — don't rely on the current state of other things.
- **Immutable** — records, no setters, never modified after creation.

### `Domain/Accounts/Account.cs` (the most important file in the codebase)

The aggregate root. Read it in this order:

1. **Private fields at the top** — the current state (`_balance`, `_isOpen`, `_processedTransfers`).
2. **The `Open()` factory** — creates a new aggregate by raising `AccountOpened`.
3. **Command methods** (`Deposit`, `Withdraw`, `InitiateTransfer`, etc.) — each validates business rules, then calls `RaiseEvent()` with a new event.
4. **The `Apply()` method at the bottom** — the only place state mutates, via switch pattern-matching on event type.

**Key insight for interviews:** notice how `Deposit()` doesn't change `_balance` directly. It raises an event. The event is what changes state, via `Apply()`. This means loading the aggregate from history produces identical state — because the exact same `Apply()` runs on each historical event.

**`_processedTransfers` is a HashSet.** That's how transfers are idempotent. If the same `TransferId` arrives twice (retry, duplicate delivery), the second one is a no-op. Critical for reliability in distributed systems.

### `Domain/Accounts/IAccountRepository.cs`

The interface the Application layer depends on. Two methods:

- `LoadAsync` — replay events to get the aggregate.
- `SaveAsync` — append uncommitted events with optimistic concurrency.

It lives in the Domain layer. That's **dependency inversion**: the Application doesn't know ESDB exists. Swap ESDB for Kafka tomorrow and the Application layer doesn't change.

---

## Application layer

Use cases as MediatR vertical slices. One folder per feature.

### `Application/Features/OpenAccount/OpenAccount.cs`

The simplest slice — use it as the template. Four things in one file:

- `OpenAccountCommand` — the input
- `OpenAccountResult` — the output
- `OpenAccountValidator` — FluentValidation rules
- `OpenAccountHandler` — the logic (call domain factory, save via repo)

### `Application/Features/Deposit/Deposit.cs`

Same shape as OpenAccount, one key difference: it `LoadAsync`es the aggregate first, calls a command method on it, then saves. That's the classic event-sourced write flow.

### `Application/Features/Withdraw/Withdraw.cs`

Identical shape to Deposit. The business rule (insufficient funds) lives in the domain, not here — the handler just delegates.

### `Application/Features/Transfer/Transfer.cs`

The most complex slice. Loads two aggregates, debits the source and saves, then credits the destination and saves. The file comment acknowledges this isn't how you'd do it in production (saga pattern would be better) and points to [ADR-0005](docs/adr/0005-transfer-simplification.md).

### `Application/Features/Queries/AccountQueries.cs`

The query side. Hits `IAccountReadStore` (Postgres), not `IAccountRepository` (ESDB). **This is the CQRS split made concrete** — same MediatR dispatch, different target store.

### `Application/Common/Abstractions/IAccountReadStore.cs`

The read-side interface plus DTOs. Infrastructure implements it against Postgres.

### `Application/Common/DependencyInjection.cs`

Registers MediatR and FluentValidation from the current assembly. One line in Program.cs picks up every slice automatically.

---

## Infrastructure layer

The real world — ESDB, Postgres, background services.

### `Infrastructure/EventStore/EventSerializer.cs`

Converts domain events to/from JSON for storage in ESDB. Maintains a type map (string name → .NET type) so deserialization knows what class to create.

**Critical interview point:** you can NEVER rename an event type string once it's in production ESDB, because old events still reference the old name. If the shape changes, add a new event version (`MoneyDepositedV2`) and upcast old events on read.

### `Infrastructure/EventStore/EventStoreAccountRepository.cs`

The real implementation of `IAccountRepository`. Two interesting parts:

- **`LoadAsync`** — reads the stream `account-{id}`, deserializes each event, calls `Account.FromHistory()`.
- **`SaveAsync`** — calculates the expected version (version before new events were applied), appends with optimistic concurrency. If another process wrote to the stream since load, ESDB throws `WrongExpectedVersionException` and we map it to `DomainException`.

Stream naming convention: `account-{id}` — one stream per aggregate, the ESDB idiom.

### `Infrastructure/ReadModels/ReadModelEntities.cs`

Three EF Core entities:

- `AccountSummaryEntity` — current balance + owner (the "current state" view).
- `TransactionEntity` — one row per money movement. Primary key = event ID, which makes projector idempotent: duplicate event delivery just fails the insert harmlessly.
- `ProjectionCheckpointEntity` — tracks the projector's position in the `$all` stream.

### `Infrastructure/ReadModels/ReadDbContext.cs`

Standard EF Core context with table/column configuration.

### `Infrastructure/ReadModels/AccountReadStore.cs`

The `IAccountReadStore` implementation. Uses `AsNoTracking()` everywhere — these are pure reads, no need for change tracking overhead.

### `Infrastructure/Projections/AccountProjector.cs` (the second-most-important file)

A `BackgroundService` that runs for the lifetime of the app. On startup:

1. Loads the last checkpoint from Postgres.
2. Subscribes to ESDB `$all` stream **from that position**.
3. For each event, updates the read models in Postgres and advances the checkpoint.

**Resilience features:**

- **Retry loop** — if the subscription drops (network blip, ESDB restart), wait 5s and reconnect.
- **Resume from checkpoint** — won't re-process events it's already seen.
- **Idempotent** — using event ID as transaction primary key means duplicate deliveries are safe.
- **Advances checkpoint even on unknown events** — prevents stalls if you add new event types later.

### `Infrastructure/DependencyInjection.cs`

Wires up the ESDB client, the repository, the DbContext, the read store, and registers the projector as a hosted service. One method call from Program.cs.

---

## API layer

The HTTP edge.

### `Api/Program.cs`

The composition root. Registers application + infrastructure, sets up Swagger and global exception handling, ensures DB schema exists, maps endpoints, runs the app.

### `Api/Endpoints/AccountEndpoints.cs`

Minimal API endpoints. Each maps to a MediatR command/query. Validation runs before dispatch. **The endpoint code is thin on purpose** — all logic is in handlers.

### `Api/DomainExceptionHandler.cs`

Implements `IExceptionHandler`. Catches `DomainException` (business rule violation) and returns 400 with a clean JSON body. Everything else bubbles to the default handler (500 + logged).

---

## Tests

### `Domain.Tests/AccountTests.cs`

The most valuable tests in the repo. Pure domain, no mocks, no DB — fast and comprehensive. The `Replay_from_history_produces_identical_state` test is the crown jewel: it directly proves the event-sourcing invariant.

### `Domain.Tests/MoneyTests.cs`

Value object tests. Short and sweet.

### `Application.Tests/HandlerTests.cs`

Handler tests with `IAccountRepository` mocked via NSubstitute. Tests the orchestration logic without needing real infrastructure.

### `Integration.Tests/ApiFixture.cs`

The shared fixture: spins up real ESDB + Postgres in Docker via Testcontainers, hosts the API in-memory, tears everything down after. Used via xUnit's `[Collection]` attribute so all integration tests share the same containers.

### `Integration.Tests/AccountFlowTests.cs`

End-to-end tests hitting the real API. The golden-path test is: open → deposit → withdraw → verify read model eventually shows correct balance. The retry loop explicitly handles **eventual consistency** — we wait up to 4 seconds for the projector to catch up.

---

## Ops files

- **`docker-compose.yml`** — three services (ESDB, Postgres, API) with health checks and dependency ordering. One command brings up the whole system.
- **`src/EventSourcedBank.Api/Dockerfile`** — multi-stage build. SDK image builds; runtime image runs. Small final image.
- **`.github/workflows/ci.yml`** — restore, build, test (unit + integration), build Docker image. Every push.

---

## How the whole thing flows — a single deposit

Reading the code top-down is easier once you've seen one full request traced through:

```
POST /accounts/{id}/deposit  {"amount":100,"currency":"USD"}
│
├─► AccountEndpoints.cs: builds DepositCommand, validates via FluentValidation
│
├─► MediatR dispatches to DepositHandler
│
├─► Handler: repository.LoadAsync(id)
│     └─► EventStoreAccountRepository reads stream "account-{id}"
│         └─► EventSerializer deserializes each ResolvedEvent into domain events
│             └─► Account.FromHistory(events) — replays, rebuilds state
│
├─► Handler: account.Deposit(Money(100, "USD"))
│     └─► Account validates: account open? amount positive? currencies match?
│     └─► Raises MoneyDeposited event; Apply() mutates _balance
│
├─► Handler: repository.SaveAsync(account)
│     └─► EventStoreAccountRepository appends with expected version
│         └─► WrongExpectedVersion → DomainException (concurrency conflict)
│
└─► HTTP 200 returned to client
        (write side done — eventually consistent from here)

Meanwhile, in the background:

AccountProjector subscription picks up the new MoneyDeposited event
│
├─► Loads AccountSummary from Postgres, adds Amount, saves
├─► Inserts a Transaction row (primary key = event ID for idempotency)
└─► Advances checkpoint

Next GET /accounts/{id} reads the updated row from Postgres.
```

That one trace covers ~80% of what this codebase is doing. Everything else is variation on this theme.
