# ADR-0016: Import the rows of an upload in a background service inside the API

**Date:** 2026-12-22. The team confirms it by merging the pull request
**Status:** accepted and built (US-13)
**Deciders:** project team

## Context

After the preview ([ADR-0015](0015-check-uploads-without-keeping-the-file.md)), the valid rows of an upload wait in `BulkUploadRows`. US-13 asks that the Issuer can make drafts of them "in the background with a progress bar", and see how many were made, skipped and failed. A file has up to 10,000 rows (NFR-PERF-02).

Making a draft is more than a copy: the institute and the roll are checked again, because either may have changed since the preview, and every draft needs its own `Create` entry in the audit log, which is a ledger table that only takes inserts. [ADR-0008](0008-plain-background-service.md) chose a plain background service for the nightly ledger check and asked to look at it again for this import. The demo host, MonsterASP.NET's free plan ([ADR-0011](0011-host-demo-on-monsterasp.md)), runs one program with 256 MB of memory, and the site may be restarted at any time. Vercel passes on each API call and stops waiting after a while ([ADR-0014](0014-pages-on-vercel.md)).

## Decision

- `POST /api/v1/bulk-uploads/{id}/import` only marks the upload `Importing` (with an `Import` audit entry) and answers `202 Accepted`. The status of the `BulkUploads` row is the job list: there is no queue table.
- A `BackgroundService` in the API, `BulkImportWorker` (in [`UploadWorker.cs`](../../src/CertVerify.Api/BulkUploads/UploadWorker.cs), whose loop the approval of a whole batch shares since [ADR-0017](0017-approve-a-batch-one-certificate-at-a-time.md)), makes the drafts. It looks for uploads still `Importing` when the API starts and when a request wakes it (`IImportQueue`), never on a timer.
- It takes 500 rows a batch (`BulkUploads:ImportBatchSize`). Each batch is one transaction ([`ImportBatchHandler`](../../src/CertVerify.Application/BulkUploads/ImportBatchHandler.cs)): lock the upload with `UPDLOCK`, check the rows again, write the drafts and the reasons with `SqlBulkCopy`, write their audit entries with one `INSERT … SELECT FROM OPENJSON`, delete the rows from `BulkUploadRows`, and count. A batch is saved whole or not at all, so a restart goes on from the next row.
- A failed batch is tried again after 10 seconds (`BulkUploads:ImportRetrySeconds`). After 3 failures in a row the upload becomes `Failed`; the drafts made so far stay, and the uploader can start the import again.
- The page asks for the counts every 1.5 seconds while the status is `Importing`.
- Sending the drafts for approval is a second action, `POST /{id}/submit`, so the Issuer can check them first. It is one `UPDATE … OUTPUT` and one `Submit` entry for each draft.

## Alternatives considered

### Make every draft in the request
- **Pros:** no background service; the answer has the final counts.
- **Cons:** 10,000 drafts took 2.5 seconds on a laptop but may take much longer on a shared host, and Vercel or the browser may give up first. A restart in the middle would leave no clear state.
- **Why not:** US-13 asks for a background import with a progress bar.

### A job library (Hangfire, Quartz.NET) or a queue (Azure Queue Storage)
- **Pros:** retries, a dashboard, jobs that survive a restart.
- **Cons:** more tables or another service to pay for and protect, and more memory on a 256 MB host.
- **Why not:** one kind of job, already recorded in `BulkUploads.Status`, needs none of it.

### A separate worker program
- **Pros:** an import cannot slow down the API.
- **Cons:** the free host runs one program.
- **Why not:** the same reason the daily ledger check runs inside the API.

### Save the drafts with EF Core
- **Pros:** one way to write.
- **Cons:** the context saves one command at a time (MERGE is refused by the ledger tables): 20,000 round trips for 10,000 drafts and their audit entries.
- **Why not:** too slow. The bulk copy of 10,000 drafts and their entries took 2.5 seconds in all.

## Consequences

**Easier**
- One more table is not needed; the upload's own row says what is left to do.
- A restart, a deploy or a crash during an import loses nothing: the worker goes on at the next start.
- The tests turn the worker off (`BulkUploads:ImportInBackground: false`) and run one batch by hand to stop an import half-way.

**Harder**
- `BulkUploadRepository` writes the `Certificates` columns past EF Core, so they must follow the model (the tests compare the drafts with the rows).
- The audit entries of a batch are written with SQL, not with the context: their columns must follow `AuditLogs`.

**Risks**
- A draft is made in the name of the uploader even if their account is switched off during the import.
- The memory of the whole process was 290 to 310 MB on macOS during an import of 10,000 rows, also with the .NET heap held to 256 MB. Whether the real host counts the same memory is not known until it runs there.
- Uploads that are never imported, and the reasons of finished ones, stay in the database until a clean-up job exists.
