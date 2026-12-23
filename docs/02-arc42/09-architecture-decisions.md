# 9. Architecture Decisions

The significant decisions, each with its options and consequences.

| ADR | Decision | Status | Date |
|-----|----------|--------|------|
| [0001](../adr/0001-no-blockchain.md) | Digital signatures and a hash-chained ledger, no blockchain | accepted | 2026-12-17 |
| [0002](../adr/0002-signed-qr-code.md) | ES256 signature inside the QR code | accepted | 2026-12-17 |
| [0003](../adr/0003-three-tiers-clean-architecture.md) | One API in three tiers, with Clean Architecture references | accepted | 2026-12-17 |
| [0004](../adr/0004-use-postgresql.md) | PostgreSQL as the database | superseded by 0009 | 2026-12-17 |
| [0005](../adr/0005-use-blazor.md) | Blazor for both websites | superseded by 0010 | 2026-12-17 |
| [0006](../adr/0006-use-maui.md) | .NET MAUI for the mobile app | superseded by 0019 | 2026-12-17 |
| [0007](../adr/0007-run-with-docker-compose.md) | Docker Compose for the whole platform | accepted and built | 2026-12-17 |
| [0008](../adr/0008-plain-background-service.md) | A plain background service for the nightly check | accepted and built | 2026-12-18 |
| [0009](../adr/0009-use-sql-server.md) | SQL Server with append-only ledger tables | accepted and built | 2026-12-22 |
| [0010](../adr/0010-use-nextjs-static-files.md) | Next.js, built to static files that the API serves | accepted and built | 2026-12-22 |
| [0011](../adr/0011-host-demo-on-monsterasp.md) | MonsterASP.NET's free plan for the course demo | accepted; the API moved to Render ([0020](../adr/0020-api-on-render.md)) | 2026-12-22 |
| [0012](../adr/0012-publish-ledger-head.md) | Publish the end of the ledger every night, outside the database | accepted and built, runs once `API_URL` is set on GitHub | 2026-12-22 |
| [0013](../adr/0013-jwt-refresh-tokens-and-2fa.md) | Short JWT, refresh tokens that work once, and 2FA for all staff | accepted and built | 2026-12-17 |
| [0014](../adr/0014-pages-on-vercel.md) | Vercel sends the pages and passes the API calls on | accepted and online | 2026-12-22 |
| [0015](../adr/0015-check-uploads-without-keeping-the-file.md) | Check an upload as it arrives, keep its rows, not the file | accepted and built | 2026-12-22 |
| [0016](../adr/0016-import-in-a-background-service-inside-the-api.md) | Import the rows of an upload in a background service inside the API | accepted and built | 2026-12-22 |
| [0017](../adr/0017-approve-a-batch-one-certificate-at-a-time.md) | Approve a whole batch one certificate at a time, in the background | accepted and built | 2026-12-22 |
| [0018](../adr/0018-rotate-to-the-key-the-server-holds.md) | Rotate the signing key to the key the server holds | accepted and built | 2026-12-22 |
| [0019](../adr/0019-scan-page-instead-of-a-phone-app.md) | A scan page on the website instead of a phone app | accepted and built | 2026-12-22 |
| [0020](../adr/0020-api-on-render.md) | The API runs on Render, not on MonsterASP.NET | accepted and online | 2026-12-22 |
| [0021](../adr/0021-describe-the-api-in-the-code.md) | Describe the API in the code, next to what it describes | accepted and built | 2026-12-23 |

0006 was never built; 0019 replaced it. 0011, 0014 and 0020 are online: the API runs on Render, the database stays on MonsterASP.NET, and the pages are on Vercel. The nightly GitHub Action of 0012
(`.github/workflows/ledger-copy.yml`) runs in a repository whose variable `API_URL` holds the address of the API. The steps are in
[plan.md](../../plan.md).

**Evidence:** `docs/00_Changes_From_Proposal.md`, `docs/03_System_Architecture.md`, `docs/adr/`
