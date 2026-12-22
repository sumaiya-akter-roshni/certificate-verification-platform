<!-- Last updated: 2026-12-22, commit 4eca3d9 -->

# Architecture codemap

.NET 10 solution `CertVerify.sln`: 6 projects in `src/`, 5 test projects in `tests/`, and the Next.js site in `web/`. One API, one SQL Server database; no message queue, no cache server. The API sends the pages and runs the nightly ledger check. This is the code as it is today. The target stack is in [document 15](../15_Three_Tier_Architecture_Plan.md).

## Running parts

```
browser --HTTPS--> Nginx --+-- ADMIN_HOST /   (staff pages, API) --------------------+
                           +-- PUBLIC_HOST /  (pages)            --------------------+
                           +-- PUBLIC_HOST /api/v1/public/       --------------------+--> Api --> SQL Server 2025
                                                                 (Api also runs the nightly ledger check)
```

- Docker networks (`deploy/docker-compose.yml`): `web` = nginx, api. `data` = db, api, the one-time setup containers, backup. Nginx cannot reach the database.
- The public address opens only the pages and `/api/v1/public/` (and `/.well-known/certificate-keys` through the page host). The staff pages (`/staff/`) and the staff API are on the admin address.
- The Blazor portals and the separate Worker are gone. The mobile app is not built yet.

## Project references

```
Api                                -> Application, Infrastructure, Verification, WebDefaults
Infrastructure                     -> Application
Application                        -> Domain, Verification
Domain, Verification, WebDefaults  -> nothing
tools/CertVerify.Tools.TestData    -> Application (only the upload column names)
```

| Project (`src/CertVerify.*`) | Job |
|---|---|
| `Domain` | Entities, enums, ledger hash chain |
| `Verification` | Canonical JSON, ES256 signature, private digest |
| `Application` | One handler per use case, validators, interfaces |
| `Infrastructure` | EF Core, Identity, signing key, PDF, QR, email, nightly check's data access |
| `Api` | HTTP endpoints, login, roles, rate limits, the pages, the nightly check |
| `WebDefaults` | Security headers, visitor's address behind the proxy |

`LayerDependencyTests` in four test projects guard these references (Domain, Application, Infrastructure, Verification). The 3-tier view of the same projects is in [document 03](../03_System_Architecture.md), section 4.1.

## Main flows

```
Issue    Issuer: create draft -> submit.  Approver: approve
         ApproveCertificateHandler, one transaction:
         CertificateIssuer: next number -> sign -> ledger entry -> audit row (saves all) -> commit
Batch    Approver: approve all of a file -> StartBatchApprovalHandler (a BatchApprovals row) -> BatchApprovalWorker
         BatchApprovalStepHandler, one transaction per certificate: the same CertificateIssuer as above
Revoke   Approver: reason + number typed again -> RevokeCertificateHandler, one transaction:
         Revoked status -> revocation row -> ledger entry -> audit row -> commit
Verify   by QR token, certificate number + registration number, exam + roll + registration, or QR text
         VerifyCertificateHandler: find -> check signature and hash -> same as ledger? -> revoked? -> log
         answer: Invalid, Tampered, Revoked or Authentic
Nightly  DailyLedgerCheck (background service in Api, 02:00 Dhaka) -> CheckLedgerHandler -> LedgerChainVerifier
         saves a LedgerCheck row; sends an email to active Super Admins if the chain is broken
```

## Entry points

- `src/CertVerify.Api/Program.cs` (with `setup-database`: migrate, create first accounts, stop)
- `src/CertVerify.Api/Ledger/DailyLedgerCheck.cs` (the nightly check, started by the API)
- `src/CertVerify.Api/BulkUploads/UploadWorker.cs` (the import and batch approval workers, started by the API)
- `web/app/` (the staff and public pages, built to static files)

More: [backend](backend.md), [frontend](frontend.md), [data](data.md), [dependencies](dependencies.md)
