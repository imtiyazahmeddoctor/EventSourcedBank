# Changelog

All notable changes to this project will be documented in this file.

Format based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/); this project follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- Initial release: event-sourced banking API
- `Account` aggregate with Open, Deposit, Withdraw, Transfer, Close commands
- EventStoreDB-backed write side with optimistic concurrency
- PostgreSQL-backed read models updated by a checkpoint-resumable projector
- Vertical slice MediatR handlers for each use case
- Minimal API endpoints with FluentValidation
- Docker Compose environment (ESDB + Postgres + API)
- Unit tests (Domain, Application) and integration tests with Testcontainers
- GitHub Actions CI pipeline
- Architecture Decision Records (ADR-0001 through ADR-0005)

[Unreleased]: https://github.com/imtiyazahmeddoctor/EventSourcedBank/compare/HEAD...HEAD
