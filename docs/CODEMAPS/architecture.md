<!-- Generated: 2026-12-21 | Files scanned: 293 | Token estimate: ~750 -->

# Architecture codemap

.NET 10 solution `CertVerify.sln`: 9 projects in `src/`, 6 test projects in `tests/`. One API, one database; no message queue, no cache server. This is the code as it is today. The target stack is in [document 15](../15_Three_Tier_Architecture_Plan.md).

## Running parts

```
browser --HTTPS--> Nginx --+-- ADMIN_HOST /   (staff pages, API) --------------------+
                           +-- PUBLIC_HOST /  (pages)            --------------------+
                           +-- PUBLIC_HOST /api/v1/public/       --------------------+--> Api --> PostgreSQL 16
                                                                     Worker (nightly) ------------^
```

- Docker networks (`deploy/docker-compose.yml`): `web` = nginx, api. `data` = db, api, worker, backup. Nginx cannot reach the database.
- The public address opens only the public pages and `/api/v1/public/`. The staff pages (`/staff/`) and the staff API are on the admin address.

## Project references

```
AdminPortal, PublicPortal          -> WebDefaults
Api                                -> Application, Infrastructure, Verification, WebDefaults
Worker                             -> Application, Infrastructure
Infrastructure                     -> Application
Application                        -> Domain, Verification
Domain, Verification, WebDefaults  -> nothing
```

| Project (`src/CertVerify.*`) | Job |
|---|---|
| `Domain` | Entities, enums, ledger hash chain |
| `Verification` | Canonical JSON, ES256 signature, private digest |
| `Application` | One handler per use case, validators, interfaces |
| `Infrastructure` | EF Core, Identity, signing key, PDF, QR, email |
| `Api` | HTTP endpoints, login, roles, rate limits |
| `Worker` | Nightly ledger check |
| `AdminPortal` | Old staff website, replaced by `web/`; not deployed |
| `PublicPortal` | Old public website, replaced by `web/`; not deployed |
| `WebDefaults` | Security headers, visitor's address behind the proxy |

`LayerDependencyTests` in five test projects guard these references. The 3-tier view of the same projects is in [document 03](../03_System_Architecture.md), section 4.1.

## Main flows

```
Issue    Issuer: create draft -> submit.  Approver: approve
         ApproveCertificateHandler, one transaction:
         next number -> sign -> ledger entry -> audit row (saves all) -> commit
Verify   by QR token, certificate number, exam + roll + registration, or QR text
         VerifyCertificateHandler: find -> check signature and hash -> revoked? -> log
         answer: Invalid, Tampered, Revoked or Authentic
Nightly  DailyLedgerCheck (02:00 Dhaka) -> CheckLedgerHandler -> LedgerChainVerifier
         saves a LedgerCheck row; sends an email if the chain is broken
```

## Entry points

- `src/CertVerify.Api/Program.cs` (with `setup-database`: migrate, create first accounts, stop)
- `src/CertVerify.AdminPortal/Program.cs`, `src/CertVerify.PublicPortal/Program.cs`
- `src/CertVerify.Worker/Program.cs`

More: [backend](backend.md), [frontend](frontend.md), [data](data.md), [dependencies](dependencies.md)
