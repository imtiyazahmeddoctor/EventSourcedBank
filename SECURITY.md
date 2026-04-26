# Security Policy

This is a portfolio project, not a production system. Do not put real money, real personal data, or production secrets into it.

## Reporting a vulnerability

If you find a security issue, please email `imtiyaz.n.ahmed@gmail.com` rather than opening a public issue. I'll respond within 7 days.

## Scope

- The API exposes no authentication by design — it's a demo.
- The default `docker-compose.yml` uses well-known development passwords. Never run this configuration in an environment reachable from the public internet.
- EventStoreDB runs with `--insecure` for local development only.
