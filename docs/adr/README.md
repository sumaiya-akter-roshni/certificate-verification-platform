# Architecture decision records

One page for each big choice: what was decided, what else was possible, and what it costs. Read the record before you change the choice.

| ADR | Decision | Status | Date |
|---|---|---|---|
| [0001](0001-no-blockchain.md) | Digital signatures and a hash-chained ledger, no blockchain | accepted | 2026-12-17 |
| [0002](0002-signed-qr-code.md) | ES256 signature inside the QR code | accepted | 2026-12-17 |
| [0003](0003-three-tiers-clean-architecture.md) | One API in three tiers, with Clean Architecture references | accepted | 2026-12-17 |
| [0004](0004-use-postgresql.md) | PostgreSQL as the database | superseded by 0009 | 2026-12-17 |
| [0005](0005-use-blazor.md) | Blazor for both websites | superseded by 0010 | 2026-12-17 |
| [0006](0006-use-maui.md) | .NET MAUI for the mobile app | superseded by 0019 | 2026-12-17 |
| [0007](0007-run-with-docker-compose.md) | Docker Compose for the whole platform | accepted | 2026-12-17 |
| [0008](0008-plain-background-service.md) | A plain background service for the nightly check | accepted | 2026-12-18 |
| [0009](0009-use-sql-server.md) | SQL Server with append-only ledger tables | accepted | 2026-12-22 |
| [0010](0010-use-nextjs-static-files.md) | Next.js, built to static files that the API serves | accepted | 2026-12-22 |
| [0011](0011-host-demo-on-monsterasp.md) | MonsterASP.NET's free plan for the course demo | accepted; the API moved to Render ([0020](0020-api-on-render.md)) | 2026-12-22 |
| [0012](0012-publish-ledger-head.md) | Publish the end of the ledger every night, outside the database | accepted | 2026-12-22 |
| [0013](0013-jwt-refresh-tokens-and-2fa.md) | Short JWT, refresh tokens that work once, and 2FA for all staff | accepted | 2026-12-17 |
| [0014](0014-pages-on-vercel.md) | Vercel sends the pages and passes the API calls on | accepted and online | 2026-12-22 |
| [0015](0015-check-uploads-without-keeping-the-file.md) | Check an upload as it arrives, keep its rows, not the file | accepted | 2026-12-22 |
| [0016](0016-import-in-a-background-service-inside-the-api.md) | Import the rows of an upload in a background service inside the API | accepted | 2026-12-22 |
| [0017](0017-approve-a-batch-one-certificate-at-a-time.md) | Approve a whole batch one certificate at a time, in the background | accepted | 2026-12-22 |
| [0018](0018-rotate-to-the-key-the-server-holds.md) | Rotate the signing key to the key the server holds | accepted | 2026-12-22 |
| [0019](0019-scan-page-instead-of-a-phone-app.md) | A scan page on the website instead of a phone app | accepted | 2026-12-22 |
| [0020](0020-api-on-render.md) | The API runs on Render, not on MonsterASP.NET | accepted and online | 2026-12-22 |
| [0021](0021-describe-the-api-in-the-code.md) | Describe the API in the code, next to what it describes | accepted | 2026-12-23 |

**0001 to 0008 and 0013 were written down later,** on 21 December 2026. Their dates come from the git history, and their reasons from documents [00](../00_Changes_From_Proposal.md) and [03](../03_System_Architecture.md) and from [pull request #43](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/43).

**0009, 0010, 0012, 0015, 0016, 0017, 0018, 0019 and 0021 are built. 0011, 0014 and 0020 are online: the API runs on Render, the database stays on MonsterASP.NET, and the pages are on Vercel.** How they fit together is in [document 15](../15_Three_Tier_Architecture_Plan.md), and the steps are in the [plan](../../plan.md).

## Add a record

1. Copy [template.md](template.md) and take the next number.
2. Keep it to one page. Name the options you rejected, and why.
3. Add it to the table above, in the same pull request as the change.

An accepted record is not rewritten. If the team changes its mind, write a new record and set the old status to `superseded by ADR-NNNN`.
