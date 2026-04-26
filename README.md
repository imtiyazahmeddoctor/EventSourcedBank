# EventSourcedBank

A banking API built to demonstrate **Event Sourcing**, **CQRS**, **Clean Architecture**, and **Vertical Slices** in production-grade .NET 9.

[![CI](https://github.com/imtiyazahmeddoctor/EventSourcedBank/actions/workflows/ci.yml/badge.svg)](https://github.com/imtiyazahmeddoctor/EventSourcedBank/actions/workflows/ci.yml)

## Why this project exists

This is a portfolio project. The banking domain is deliberately simple so the architecture can be the star. It's designed to answer, in one repository, the question: *"Can this person actually build an event-sourced system with a clean read/write split, or only talk about it?"*

## What it does

A REST API for a toy bank:

| Endpoint | Purpose |
|---|---|
| `POST /accounts` | Open a new account |
| `POST /accounts/{id}/deposit` | Deposit money |
| `POST /accounts/{id}/withdraw` | Withdraw money (rejects on insufficient funds) |
| `POST /accounts/{id}/transfer` | Transfer between two accounts |
| `GET /accounts/{id}` | Current balance & owner (from read model) |
| `GET /accounts/{id}/transactions` | Transaction history (from read model) |

Swagger UI is available at `/swagger` when running.

## Architecture at a glance

```
API ──► MediatR slice ──► Domain aggregate ──► EventStoreDB (source of truth)
                                                       │
                                                       │ $all subscription
                                                       ▼
                                              Projector (hosted service)
                                                       │
                                                       ▼
                                              PostgreSQL (read models)
                                                       ▲
API ──► MediatR slice ──► Read store ──────────────────┘
```

Full diagram: [docs/architecture.md](docs/architecture.md)

### Key decisions (with full ADRs)

1. [Event Sourcing over state-based persistence](docs/adr/0001-event-sourcing-vs-state-based.md)
2. [EventStoreDB over Marten](docs/adr/0002-eventstoredb-over-marten.md)
3. [Vertical slices with MediatR](docs/adr/0003-vertical-slices-with-mediatr.md)
4. [Read-model projections in Postgres](docs/adr/0004-read-model-projections.md)
5. [Transfer simplification](docs/adr/0005-transfer-simplification.md)

Full file-by-file code walkthrough: [docs/CODE_WALKTHROUGH.md](docs/CODE_WALKTHROUGH.md)

## Tech stack

- **.NET 9**, C#, ASP.NET Core Minimal API
- **EventStoreDB** (gRPC client) — write-side source of truth
- **PostgreSQL** + **EF Core 9** — read-side projections
- **MediatR** + **FluentValidation** — vertical slice dispatch and input validation
- **xUnit** + **FluentAssertions** + **NSubstitute** — unit tests
- **Testcontainers** — real ESDB + Postgres in integration tests
- **Docker Compose** — one-command local environment
- **GitHub Actions** — CI

## Run it

### Prerequisites
- Docker + Docker Compose
- .NET 9 SDK (only if running outside Docker)

### One-command start

```bash
docker compose up --build
```

Then:
- API: http://localhost:8080
- Swagger: http://localhost:8080/swagger
- EventStoreDB UI: http://localhost:2113
- Postgres: localhost:5432 (`postgres` / `postgres`)

### Try it with curl

```bash
# 1. Open an account
ACCOUNT=$(curl -s -X POST http://localhost:8080/accounts \
  -H "Content-Type: application/json" \
  -d '{"ownerName":"Imtiyaz Ahmed","currency":"USD"}' | jq -r .accountId)

echo "Account: $ACCOUNT"

# 2. Deposit
curl -X POST http://localhost:8080/accounts/$ACCOUNT/deposit \
  -H "Content-Type: application/json" \
  -d '{"amount":1000,"currency":"USD","reference":"salary"}'

# 3. Withdraw
curl -X POST http://localhost:8080/accounts/$ACCOUNT/withdraw \
  -H "Content-Type: application/json" \
  -d '{"amount":250,"currency":"USD","reference":"rent"}'

# 4. Read current state (via projections in Postgres)
curl http://localhost:8080/accounts/$ACCOUNT
# { "balance": 750, ... }

# 5. See history
curl http://localhost:8080/accounts/$ACCOUNT/transactions
```

### Run tests

```bash
dotnet test
```

The integration tests use Testcontainers — Docker must be running.

## Repository layout

```
src/
├── EventSourcedBank.Domain/          # Aggregates, events, value objects (zero dependencies)
├── EventSourcedBank.Application/     # MediatR slices, one folder per feature
├── EventSourcedBank.Infrastructure/  # ESDB client, EF Core, projector
└── EventSourcedBank.Api/             # Minimal API, Program.cs, Dockerfile

tests/
├── EventSourcedBank.Domain.Tests/        # Pure domain tests (fastest, most valuable)
├── EventSourcedBank.Application.Tests/   # Handler tests with mocked repos
└── EventSourcedBank.Integration.Tests/   # End-to-end against real ESDB + Postgres

docs/
├── architecture.md
└── adr/                              # Architecture Decision Records
```

## What this project deliberately does NOT do

- **Authentication / authorization.** Out of scope; would be added as middleware in a real system.
- **A real transfer saga.** Transfer is implemented as sequential debit-then-credit; production would use a saga with compensations. See [ADR-0005](docs/adr/0005-transfer-simplification.md).
- **Event schema migration.** Only the initial event shapes exist. Real systems need upcasters.
- **Snapshotting.** Aggregates with thousands of events would benefit from periodic snapshots; not needed at this scale.

Each of these is a deliberate scope decision, not an oversight.

## About

Built by **Imtiyaz Ahmed** — Senior Software Specialist, DP World Dubai — as part of a 6-month portfolio project to demonstrate full-stack + event-driven architecture skills.

Companion projects: [SmartPort](#), [SecureGate AI](#), [DevMate](#), and more at [github.com/imtiyazahmeddoctor](https://github.com/imtiyazahmeddoctor).

---

## Other docs in this repo

- [Code Walkthrough](docs/CODE_WALKTHROUGH.md) — file-by-file tour of the codebase
- [Architecture](docs/architecture.md) — system diagram and data flow
- [Architecture Decision Records](docs/adr/) — every major decision, written down
- [CONTRIBUTING](CONTRIBUTING.md) — development setup and conventions
- [CHANGELOG](CHANGELOG.md)
- [SECURITY](SECURITY.md)
- [LICENSE](LICENSE) — MIT
