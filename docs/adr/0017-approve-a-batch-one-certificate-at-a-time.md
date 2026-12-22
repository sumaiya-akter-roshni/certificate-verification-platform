# ADR-0017: Approve a whole batch one certificate at a time, in the background

**Date:** 2026-12-22. The team confirms it by merging the pull request
**Status:** accepted and built (US-14)
**Deciders:** project team

## Context

After the import ([ADR-0016](0016-import-in-a-background-service-inside-the-api.md)), the Issuer sends the drafts of an upload for approval with one action. US-14 asks the same for the Approver: one action approves every pending certificate of the batch, but "each certificate is still signed separately", and the creator rule (FR-BULK-07) still applies: nobody approves a certificate they created.

Approving one certificate ([`ApproveCertificateHandler`](../../src/CertVerify.Application/Certificates/ApproveCertificateHandler.cs)) is one transaction: the next certificate number, a fresh salt, the canonical hash, an ES256 signature, a ledger entry under an application lock (`sp_getapplock`, 10 seconds), and an `Approve` audit entry. The ledger is one chain, so certificates are added to it one after another anyway. A batch has up to 10,000 certificates (NFR-PERF-02). The host runs one program and may restart at any time ([ADR-0011](0011-host-demo-on-monsterasp.md)).

## Decision

- `POST /api/v1/bulk-uploads/{id}/approve` (Approver) adds a row to a new table, `BatchApprovals`, with status `Approving`, writes an `ApproveBatch` audit entry and answers `202 Accepted`. The row records the Approver, the certificates it set out to approve (`TotalRows`), the waiting certificates the Approver created and leaves (`SkippedRows`), and how many it approved so far (`ApprovedRows`). A filtered unique index allows one running approval per upload, and the start locks the upload row with `UPDLOCK`.
- A background service, `BatchApprovalWorker`, does the work. It shares its loop with the import worker ([`UploadWorker`](../../src/CertVerify.Api/BulkUploads/UploadWorker.cs)): it looks for work when the API starts and when a request wakes it, and stops a run after 3 failures in a row (`BulkUploads:ApprovalRetrySeconds` between tries).
- Each step ([`BatchApprovalStepHandler`](../../src/CertVerify.Application/BulkUploads/BatchApprovalStepHandler.cs)) is one transaction: lock the run, take the next waiting certificate of the upload by roll, issue it with [`CertificateIssuer`](../../src/CertVerify.Application/Certificates/CertificateIssuer.cs), the code that one approval uses too, raise `ApprovedRows`, and commit. When none is left, the run is `Completed` with an `ApproveBatchCompleted` audit entry.
- A step skips the Approver's own certificates and every certificate sent after the run started: the Approver did not see those. A certificate that someone else approved or rejected meanwhile is left as it is; one changed during its own step fails the save on its row version and is read again at once, without counting as a failure.
- Each step asks again whether the Approver's account is active and still has the Approver or Super Admin role. If not, the run stops at once, as switching an account off ends its sessions. A stopped run writes an `ApproveBatchFailed` audit entry with its reason.
- `GET /bulk-uploads/batches` lists the uploads with waiting certificates and says how many the reader created; `GET /bulk-uploads/{id}/approval` says how far the newest run is. The page asks every 1.5 seconds while it runs, as it does for the import.

## Alternatives considered

### All certificates in one transaction
- **Pros:** all or nothing; no table for runs.
- **Cons:** 10,000 signatures and ledger entries hold the ledger lock for the whole time, so every single approval and revocation waits or fails after 10 seconds. One bad certificate would undo all the others. A restart throws away the work done.
- **Why not:** the ledger lock makes it unusable for other staff while it runs.

### Approve in the request, one transaction per certificate
- **Pros:** no background service; the answer has the final counts.
- **Cons:** a large batch takes longer than Vercel and the browser wait, and a restart in the middle leaves no record of what was asked.
- **Why not:** the same reason the import runs in the background ([ADR-0016](0016-import-in-a-background-service-inside-the-api.md)).

### Sign one hash for the whole batch (a Merkle root)
- **Pros:** one signature for 10,000 certificates.
- **Cons:** every certificate would need its own proof, its QR and PDF would change, and the public verification would change with them.
- **Why not:** US-14 asks that each certificate is still signed on its own. A Merkle root over the ledger is a separate question (issue #26).

### Keep the run state only in memory
- **Pros:** no new table.
- **Cons:** a restart forgets that an Approver asked; the page has nothing to show; the audit log cannot say who approved the batch and what was left.
- **Why not:** the run must survive a restart, like the import.

## Consequences

**Easier**
- A certificate of a batch is signed, numbered, chained and audited exactly like one approved by hand: one code path, already tested.
- Single approvals and revocations wait for at most one certificate of a running batch, not for the whole batch.
- A restart goes on with the next certificate; a run that stopped can be started again, and what it approved stays approved.

**Harder**
- `ApprovedRows` is raised in the transaction of each certificate, so it always matches what was issued. `TotalRows` is counted at the start: it is higher when certificates are rejected meanwhile (the result says how many were left), and it grows when a certificate sent in the moment of the start is approved too, so `ApprovedRows` never passes it.
- Two background services now run in the API, sharing one base class: a change to the loop affects both.
- The worker approves one file after another: a second file waits until the first is finished. While a step keeps failing, the worker waits `BulkUploads:ApprovalRetrySeconds` (10 s) before it looks again, so an approval started in that time begins only then.

**Risks**
- 10,000 certificates take one transaction each. On a laptop, with SQL Server 2025 in Docker under x86 emulation, approving 10,000 took 190 to 195 s in two runs (about 19 to 20 ms a certificate). The shared host is not measured yet.
- The API process used 324 to 358 MB at the peak of those 10,000 approvals (RSS on macOS, after a 10,000-row import in the same process). The host gives 256 MB, so this must be watched on the real site.
- A certificate that fails every time (for example through a bug in building its signed text) stops the run after 3 tries, and every new run stops at it again; it must then be approved or rejected by hand. No such certificate is known today: the foreign keys keep its exam and institute in place.
