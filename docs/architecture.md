# Architecture

## System Context

```
                         ┌──────────────┐
   HTTP client ─────────►│  Minimal API │
                         │  (ASP.NET 9) │
                         └──────┬───────┘
                                │ MediatR dispatch
                                ▼
                   ┌────────────────────────┐
                   │  Application Slices    │
                   │  OpenAccount/Deposit/  │
                   │  Withdraw/Transfer/    │
                   │  Queries               │
                   └────────┬───────────────┘
                            │
            ┌───────────────┴──────────────┐
            │                              │
         writes                          reads
            │                              │
            ▼                              ▼
  ┌─────────────────┐              ┌──────────────┐
  │ IAccountRepo    │              │ IAccountRead │
  │ (ESDB backed)   │              │ Store (PG)   │
  └────────┬────────┘              └──────┬───────┘
           │                              ▲
           │ append events                │ query
           ▼                              │
  ┌─────────────────┐                     │
  │  EventStoreDB   │                     │
  │  (source of     │                     │
  │  truth)         │                     │
  └────────┬────────┘                     │
           │ $all subscription            │
           ▼                              │
  ┌─────────────────┐                     │
  │   Projector     │── updates ─────────►│
  │  (BackgroundSvc)│                     │
  └─────────────────┘              ┌──────┴──────┐
                                   │ PostgreSQL  │
                                   │  read models│
                                   └─────────────┘
```

## Layers (Clean Architecture)

| Layer | Knows about | Responsibility |
|---|---|---|
| Domain | nothing | Aggregates, events, value objects, business rules |
| Application | Domain | Use-case orchestration via MediatR slices |
| Infrastructure | Application + Domain | ESDB client, EF Core, projector |
| API | Application + Infrastructure | HTTP endpoints, DI wiring, exception handling |

Dependencies point inward only. The Domain has zero external references — it's pure C# and compiles without any NuGet packages.

## Write Path

1. Client `POST /accounts/{id}/deposit`
2. Minimal API endpoint builds `DepositCommand`, validates via FluentValidation
3. `IMediator.Send` dispatches to `DepositHandler`
4. Handler calls `IAccountRepository.LoadAsync` — ESDB reads stream `account-{id}`, replays events into a new `Account` aggregate
5. Handler calls `account.Deposit(...)` — domain validates rules, raises `MoneyDeposited` event
6. Handler calls `IAccountRepository.SaveAsync` — ESDB appends events with optimistic concurrency check
7. HTTP 200 returned

## Read Path

1. Background `AccountProjector` subscribes to ESDB `$all` stream from its persisted checkpoint
2. For each event, it updates the Postgres read models (`account_summaries`, `transactions`)
3. Checkpoint is advanced after each event, so restarts resume cleanly
4. Client `GET /accounts/{id}` hits `AccountReadStore`, which reads Postgres directly

## Consistency Model

- **Write side:** strongly consistent per aggregate. Optimistic concurrency on stream version prevents lost updates.
- **Read side:** eventually consistent. Typical lag is milliseconds. The API does not block writes on projection completion.
