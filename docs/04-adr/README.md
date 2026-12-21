# Architecture Decision Records

This folder records the significant technical decisions of the Certificate Verification Platform in
the [MADR](https://adr.github.io/madr/) format: one file per decision, numbered, never deleted.

| ADR | Title | Status | Date |
|-----|-------|--------|------|
| [0001](0001-use-markdown-architectural-decision-records.md) | Use Markdown Architectural Decision Records | accepted | 2026-12-21 |
| [0002](0002-use-digital-signatures-and-a-hash-chained-ledger-instead-of-blockchain.md) | Use digital signatures and a hash-chained ledger instead of blockchain | accepted | 2026-12-17 |
| [0003](0003-use-aspnet-core-with-a-clean-architecture-modular-monolith.md) | Use ASP.NET Core with a Clean Architecture modular monolith | accepted | 2026-12-17 |
| [0004](0004-use-postgresql-with-ef-core-and-database-enforced-rules.md) | Use PostgreSQL with EF Core and database-enforced rules | accepted | 2026-12-17 |
| [0005](0005-use-jwt-access-tokens-with-rotating-refresh-tokens-and-mandatory-2fa.md) | Use JWT access tokens with rotating refresh tokens and mandatory 2FA | accepted | 2026-12-17 |
| [0006](0006-use-blazor-server-rendered-portals-that-call-the-api-from-the-server.md) | Use Blazor server-rendered portals that call the API from the server | accepted | 2026-12-17 |
| [0007](0007-use-nextjs-for-the-web-frontends.md) | Use Next.js for the web frontends | proposed | 2026-12-21 |

## Adding a decision

1. Copy [template.md](template.md) to the next free number: `NNNN-short-title.md`.
2. Fill it in with `status: proposed` and open a pull request with the code change.
3. Set `status: accepted` when the pull request is merged, and add a row to this table and to
   [arc42 §9](../02-arc42/09-architecture-decisions.md).
4. To change an accepted decision, write a new ADR and set the old one to
   `superseded by ADR-NNNN`. Do not edit the old ADR's content.
