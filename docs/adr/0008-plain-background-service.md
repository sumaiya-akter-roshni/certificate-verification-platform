# ADR-0008: A plain background service for the nightly check

**Date:** 2026-12-18 (written down on 2026-12-21)
**Status:** accepted. Since 2026-12-22 the service runs inside the API (`src/CertVerify.Api/Ledger/DailyLedgerCheck.cs`); `CertVerify.Worker` is deleted, because the free host runs only one program
**Deciders:** project team, in [pull request #43](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/pull/43)

## Context

The ledger must be checked every night at 02:00 Dhaka time. The first design used Hangfire for all background jobs, but only this one job exists.

## Decision

A plain .NET `BackgroundService` in `CertVerify.Worker` runs the check. If a night was missed, it runs at the next start.

## Alternatives considered

### Hangfire
- **Pros:** retries, a dashboard, and jobs that survive a restart because they are stored in the database.
- **Cons:** another package, its own tables, and a dashboard that must be protected.
- **Why not:** one daily job does not need a job queue.

## Consequences

**Easier**
- No extra package and no extra tables.
- The same class can run inside the API, where the hosting allows only one program. A trial of that worked.

**Harder**
- There are no automatic retries. A failed check is tried again on the next night, or with **Check now**.

**Risks**
- Bulk import ([US-13](https://github.com/sumaiya-akter-roshni/certificate-verification-platform/issues/13)) may need a real queue. Look at this decision again then. Looked at again on 2026-12-22: it needs none, and runs as a second plain background service ([ADR-0016](0016-import-in-a-background-service-inside-the-api.md)). The approval of a whole batch (US-14) is a third, on the same loop ([ADR-0017](0017-approve-a-batch-one-certificate-at-a-time.md)).
