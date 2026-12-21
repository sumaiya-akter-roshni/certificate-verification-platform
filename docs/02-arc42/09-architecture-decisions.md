# 9. Architecture Decisions

The significant decisions, each with its options and consequences.

| ADR | Title | Status | Date |
|-----|-------|--------|------|
| [0001](../04-adr/0001-use-markdown-architectural-decision-records.md) | Use Markdown Architectural Decision Records | accepted | 2026-12-21 |
| [0002](../04-adr/0002-use-digital-signatures-and-a-hash-chained-ledger-instead-of-blockchain.md) | Use digital signatures and a hash-chained ledger instead of blockchain | accepted | 2026-12-17 |
| [0003](../04-adr/0003-use-aspnet-core-with-a-clean-architecture-modular-monolith.md) | Use ASP.NET Core with a Clean Architecture modular monolith | accepted | 2026-12-17 |
| [0004](../04-adr/0004-use-postgresql-with-ef-core-and-database-enforced-rules.md) | Use PostgreSQL with EF Core and database-enforced rules | accepted | 2026-12-17 |
| [0005](../04-adr/0005-use-jwt-access-tokens-with-rotating-refresh-tokens-and-mandatory-2fa.md) | Use JWT access tokens with rotating refresh tokens and mandatory 2FA | accepted | 2026-12-17 |
| [0006](../04-adr/0006-use-blazor-server-rendered-portals-that-call-the-api-from-the-server.md) | Use Blazor server-rendered portals that call the API from the server | accepted | 2026-12-17 |
| [0007](../04-adr/0007-use-nextjs-for-the-web-frontends.md) | Use Next.js for the web frontends | proposed | 2026-12-21 |

ADR-0002 to ADR-0006 were backfilled from the code and the existing documents. ADR-0007 is proposed:
the code still uses Blazor.

**Evidence:** `docs/00_Changes_From_Proposal.md`, `docs/03_System_Architecture.md`
