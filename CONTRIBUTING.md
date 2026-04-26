# Contributing

Thanks for looking at EventSourcedBank. This is a portfolio project, so external contributions are unlikely — but if you're reading this as a recruiter or engineer reviewing the code, here's how the repo is maintained.

## Development setup

### Prerequisites
- .NET 9 SDK
- Docker + Docker Compose
- Git

### Clone and build

```bash
git clone https://github.com/imtiyazahmeddoctor/EventSourcedBank.git
cd EventSourcedBank
dotnet restore
dotnet build
```

### Run locally

```bash
docker compose up --build
```

- API: http://localhost:8080
- Swagger: http://localhost:8080/swagger
- ESDB UI: http://localhost:2113
- Postgres: localhost:5432 (`postgres` / `postgres`)

### Run tests

```bash
# Unit tests only (fast, no Docker)
dotnet test tests/EventSourcedBank.Domain.Tests
dotnet test tests/EventSourcedBank.Application.Tests

# Integration tests (requires Docker running for Testcontainers)
dotnet test tests/EventSourcedBank.Integration.Tests

# Everything
dotnet test
```

## Project principles

- **Domain has zero external dependencies.** If you're tempted to add a NuGet reference to the Domain project, stop and put it in Infrastructure instead.
- **Events are immutable and append-only.** You can add new event types; you cannot modify existing ones in place.
- **The Apply() method is the only place state mutates.** If a command method sets state directly, that's a bug.
- **Every architectural decision lives in an ADR.** See `docs/adr/`. If you're adding a new decision point (new pattern, new tool), write an ADR.

## Commit style

Follow [Conventional Commits](https://www.conventionalcommits.org/):

```
feat(account): add close-account endpoint
fix(projector): advance checkpoint on unknown events
docs(adr): add decision record for snapshotting
test(domain): cover transfer idempotency edge case
refactor(infra): extract event serializer
chore(ci): bump dotnet action to v5
```

## Pull request checklist

- [ ] Domain logic is tested
- [ ] New architectural decisions have an ADR
- [ ] CI is green
- [ ] No new dependencies in Domain project
- [ ] README updated if behavior changes
